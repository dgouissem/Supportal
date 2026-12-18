using Shouldly;
using Supportal.Auditing;
using Supportal.Corrections;
using Supportal.DatabaseContexts;
using Supportal.Infrastructure;
using Supportal.Metadata;
using Supportal.Safety;
using Volo.Abp;
using Xunit;

namespace Supportal.Integration;

public class CorrectionWorkflowTests : SupportalTestBase
{
    private IDataCorrectionAppService Corrections => GetRequiredService<IDataCorrectionAppService>();
    private IApprovalAppService Approvals => GetRequiredService<IApprovalAppService>();

    private static PrepareRecordChangeInput UpdateCustomer(Guid tableId, string id, Dictionary<string, string?> values, string incident = "INC-42") => new()
    {
        TableId = tableId,
        Operation = CorrectionOperationType.Update,
        Key = new() { ["Id"] = id },
        Values = values,
        IncidentReference = incident,
        Justification = "Customer asked for a correction"
    };

    private PrepareRecordChangeInput PayInvoiceLine(string invoiceNo, string line) => new()
    {
        TableId = InvoicesTableId,
        Operation = CorrectionOperationType.Update,
        Key = new() { ["InvoiceNo"] = invoiceNo, ["Line"] = line },
        Values = new() { ["Status"] = "PAID" },
        IncidentReference = "INC-7",
        Justification = "Payment received"
    };

    [Fact]
    public async Task Low_risk_update_runs_immediately_and_is_audited_with_before_and_after()
    {
        var preview = await AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(CrmContextId,
            UpdateCustomer(CustomersTableId, "2", new() { ["Status"] = "ACTIVE", ["Email"] = "bob.stone@example.com" })));

        preview.RiskLevel.ShouldBe(RiskLevel.Low);
        preview.RequiresApproval.ShouldBeFalse();
        preview.Request.Details.Single(d => d.ColumnName == "Status").OldValue.ShouldBe("BLOCKED");

        var executed = await AsUserAsync(EngineerId, () => Corrections.SubmitAsync(preview.Request.Id, new SubmitCorrectionInput { Confirmed = true }));
        executed.Status.ShouldBe(CorrectionStatus.Executed);
        executed.AffectedRows.ShouldBe(1);

        TargetDatabaseFactory.Scalar(CrmPath, "SELECT Status FROM Customers WHERE Id = 2").ShouldBe("ACTIVE");
        TargetDatabaseFactory.Scalar(CrmPath, "SELECT Email FROM Customers WHERE Id = 2").ShouldBe("bob.stone@example.com");

        var audit = await AsUserAsync(AdminId, () => GetRequiredService<ISupportalAuditLogAppService>()
            .GetModificationLogsAsync(new GetAuditLogsInput { DatabaseContextId = CrmContextId }));
        var entry = audit.Items.Single(a => a.DataCorrectionRequestId == executed.Id);
        entry.Outcome.ShouldBe(OperationOutcome.Succeeded);
        entry.IncidentReference.ShouldBe("INC-42");
        entry.PreviousValuesJson!.ShouldContain("BLOCKED");
        entry.NewValuesJson!.ShouldContain("bob.stone@example.com");
        entry.UserId.ShouldBe(EngineerId);
    }

    [Fact]
    public async Task Sensitive_columns_need_the_sensitive_grant_and_stay_masked_in_audit()
    {
        // The engineer can't see Ssn, so they can't change it either.
        var denied = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(CrmContextId,
            UpdateCustomer(CustomersTableId, "1", new() { ["Ssn"] = "999-88-7777" }))));
        denied.Code.ShouldBe(SupportalErrorCodes.ColumnNotEditable);

        await AsUserAsync(AdminId, () => GetRequiredService<IDatabaseContextAppService>().SetPermissionAsync(CrmContextId, new SetDatabaseContextPermissionDto
        {
            ProviderName = PermissionGrantProviderNames.User,
            ProviderKey = AdminId.ToString(),
            AllowedOperations = TableOperations.All,
            CanViewSensitiveData = true
        }));

        var preview = await AsUserAsync(AdminId, () => Corrections.PrepareRecordChangeAsync(CrmContextId,
            UpdateCustomer(CustomersTableId, "1", new() { ["Ssn"] = "999-88-7777" })));
        preview.Request.Details.Single(d => d.ColumnName == "Ssn").IsSensitive.ShouldBeTrue();

        var done = await AsUserAsync(AdminId, () => Corrections.SubmitAsync(preview.Request.Id, new SubmitCorrectionInput { Confirmed = true }));
        done.Status.ShouldBe(CorrectionStatus.Executed);
        TargetDatabaseFactory.Scalar(CrmPath, "SELECT Ssn FROM Customers WHERE Id = 1").ShouldBe("999-88-7777");

        var audit = await AsUserAsync(AdminId, () => GetRequiredService<ISupportalAuditLogAppService>()
            .GetModificationLogsAsync(new GetAuditLogsInput { DatabaseContextId = CrmContextId }));
        var entry = audit.Items.Single(a => a.DataCorrectionRequestId == done.Id);
        entry.NewValuesJson!.ShouldNotContain("999-88-7777");
        entry.PreviousValuesJson!.ShouldNotContain("111-22-3333");
    }

    [Fact]
    public async Task Concurrent_change_after_preparation_is_a_conflict_and_nothing_is_written()
    {
        var preview = await AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(CrmContextId,
            UpdateCustomer(CustomersTableId, "3", new() { ["CreditLimit"] = "900" })));

        // Someone changes the row directly in the application after the preview was taken.
        TargetDatabaseFactory.Execute(CrmPath, "UPDATE Customers SET CreditLimit = 800 WHERE Id = 3");

        // The execution outcome is recorded on the request rather than thrown, so the UI can show it.
        var result = await AsUserAsync(EngineerId,
            () => Corrections.SubmitAsync(preview.Request.Id, new SubmitCorrectionInput { Confirmed = true }));
        result.Status.ShouldBe(CorrectionStatus.Failed);
        result.ExecutionError!.ShouldContain(SupportalErrorCodes.CorrectionConcurrencyConflict);
        TargetDatabaseFactory.Scalar(CrmPath, "SELECT CreditLimit FROM Customers WHERE Id = 3").ShouldBe(800L);
    }

    [Fact]
    public async Task Concurrency_token_detects_a_change_to_any_column()
    {
        // RowVersion stays hidden from users but is checked on every write.
        await AsUserAsync(AdminId, () => GetRequiredService<IMetadataAppService>().UpdateColumnsAsync(CrmContextId, CustomersTableId, new List<UpdateAuthorizedColumnDto>
        {
            new() { ColumnName = "RowVersion", IsVisible = false, IsConcurrencyToken = true }
        }));

        var preview = await AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(CrmContextId,
            UpdateCustomer(CustomersTableId, "1", new() { ["Status"] = "BLOCKED" })));
        preview.Request.Details.ShouldNotContain(d => d.ColumnName == "RowVersion");

        // Another application edits a different column and bumps the version.
        TargetDatabaseFactory.Execute(CrmPath, "UPDATE Customers SET Email = 'alice2@example.com', RowVersion = RowVersion + 1 WHERE Id = 1");

        var result = await AsUserAsync(EngineerId, () => Corrections.SubmitAsync(preview.Request.Id, new SubmitCorrectionInput { Confirmed = true }));
        result.Status.ShouldBe(CorrectionStatus.Failed);
        result.ExecutionError!.ShouldContain(SupportalErrorCodes.CorrectionConcurrencyConflict);
        result.ExecutionError!.ShouldContain("changed by someone else");
        TargetDatabaseFactory.Scalar(CrmPath, "SELECT Status FROM Customers WHERE Id = 1").ShouldBe("ACTIVE");
    }

    [Fact]
    public async Task Values_are_validated_against_the_column_rules()
    {
        var invalid = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(CrmContextId,
            UpdateCustomer(CustomersTableId, "1", new() { ["Status"] = "DELETED" }))));
        invalid.Code.ShouldBe(SupportalErrorCodes.ValueValidationFailed);

        var readOnlyColumn = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(CrmContextId,
            UpdateCustomer(CustomersTableId, "1", new() { ["Id"] = "77" }))));
        readOnlyColumn.Code.ShouldBe(SupportalErrorCodes.ColumnNotEditable);

        var hiddenColumn = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(CrmContextId,
            UpdateCustomer(CustomersTableId, "1", new() { ["InternalNotes"] = "x" }))));
        hiddenColumn.Code.ShouldBeOneOf(SupportalErrorCodes.ColumnNotAuthorized, SupportalErrorCodes.ColumnNotEditable);

        var missing = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(CrmContextId,
            UpdateCustomer(CustomersTableId, "404", new() { ["Status"] = "ACTIVE" }))));
        missing.Code.ShouldBe(SupportalErrorCodes.RecordNotFound);
    }

    [Fact]
    public async Task Incident_reference_is_required_and_validated()
    {
        var invalid = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(CrmContextId,
            UpdateCustomer(CustomersTableId, "1", new() { ["Status"] = "ACTIVE" }, incident: "not a ticket!"))));
        invalid.Code.ShouldBe(SupportalErrorCodes.IncidentReferenceInvalid);

        await Should.ThrowAsync<Exception>(() => AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(CrmContextId,
            UpdateCustomer(CustomersTableId, "1", new() { ["Status"] = "ACTIVE" }, incident: ""))));
    }

    [Fact]
    public async Task Production_update_requires_typing_the_context_code()
    {
        var preview = await AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(BillingContextId, PayInvoiceLine("INV-1", "2")));
        preview.RiskLevel.ShouldBe(RiskLevel.Medium);
        preview.RequiresConfirmation.ShouldBeTrue();
        preview.RequiresApproval.ShouldBeFalse();
        preview.ConfirmationCode.ShouldBe("BILLING-PROD");

        var noCode = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId,
            () => Corrections.SubmitAsync(preview.Request.Id, new SubmitCorrectionInput { Confirmed = true })));
        noCode.Code.ShouldBe(SupportalErrorCodes.ConfirmationRequired);

        var wrongCode = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId,
            () => Corrections.SubmitAsync(preview.Request.Id, new SubmitCorrectionInput { Confirmed = true, ConfirmationCode = "CRM-DEV" })));
        wrongCode.Code.ShouldBe(SupportalErrorCodes.ConfirmationRequired);
        TargetDatabaseFactory.Scalar(BillingPath, "SELECT Status FROM Invoices WHERE InvoiceNo = 'INV-1' AND Line = 2").ShouldBe("OPEN");

        var done = await AsUserAsync(EngineerId,
            () => Corrections.SubmitAsync(preview.Request.Id, new SubmitCorrectionInput { Confirmed = true, ConfirmationCode = "BILLING-PROD" }));
        done.Status.ShouldBe(CorrectionStatus.Executed);

        // Composite key: only line 2 of INV-1 changed.
        TargetDatabaseFactory.Scalar(BillingPath, "SELECT Status FROM Invoices WHERE InvoiceNo = 'INV-1' AND Line = 2").ShouldBe("PAID");
        TargetDatabaseFactory.Scalar(BillingPath, "SELECT Status FROM Invoices WHERE InvoiceNo = 'INV-1' AND Line = 1").ShouldBe("OPEN");
    }

    [Fact]
    public async Task Production_delete_is_high_risk_and_needs_another_users_approval()
    {
        var preview = await AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(BillingContextId, new PrepareRecordChangeInput
        {
            TableId = InvoicesTableId,
            Operation = CorrectionOperationType.Delete,
            Key = new() { ["InvoiceNo"] = "INV-3", ["Line"] = "1" },
            IncidentReference = "INC-9",
            Justification = "Duplicate invoice"
        }));
        preview.RiskLevel.ShouldBe(RiskLevel.High);
        preview.RequiresApproval.ShouldBeTrue();

        var pending = await AsUserAsync(EngineerId, () => Corrections.SubmitAsync(preview.Request.Id,
            new SubmitCorrectionInput { Confirmed = true, ConfirmationCode = "BILLING-PROD" }));
        pending.Status.ShouldBe(CorrectionStatus.PendingApproval);
        TargetDatabaseFactory.Scalar(BillingPath, "SELECT COUNT(*) FROM Invoices").ShouldBe(4L);

        // Executing before approval is refused.
        var early = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Corrections.ExecuteAsync(preview.Request.Id,
            new ExecuteCorrectionInput { Confirmed = true, ConfirmationCode = "BILLING-PROD" })));
        early.Code.ShouldBeOneOf(SupportalErrorCodes.CorrectionApprovalRequired, SupportalErrorCodes.CorrectionInvalidState);

        // The approver sees it; a user without the approve grant cannot approve.
        var queue = await AsUserAsync(ApproverId, () => Approvals.GetPendingListAsync(new GetCorrectionsInput()));
        queue.Items.ShouldContain(r => r.Id == preview.Request.Id);
        await Should.ThrowAsync<Exception>(() => AsUserAsync(OutsiderId, () => Approvals.ApproveAsync(preview.Request.Id, new ReviewCorrectionInput())));

        var approved = await AsUserAsync(ApproverId, () => Approvals.ApproveAsync(preview.Request.Id, new ReviewCorrectionInput { Comment = "Checked with finance" }));
        approved.Status.ShouldBe(CorrectionStatus.Approved);
        TargetDatabaseFactory.Scalar(BillingPath, "SELECT COUNT(*) FROM Invoices").ShouldBe(4L);

        // Only the requester runs it.
        var notOwner = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(ApproverId, () => Corrections.ExecuteAsync(preview.Request.Id,
            new ExecuteCorrectionInput { Confirmed = true, ConfirmationCode = "BILLING-PROD" })));
        notOwner.Code.ShouldBe(SupportalErrorCodes.CorrectionNotOwner);

        var executed = await AsUserAsync(EngineerId, () => Corrections.ExecuteAsync(preview.Request.Id,
            new ExecuteCorrectionInput { Confirmed = true, ConfirmationCode = "BILLING-PROD" }));
        executed.Status.ShouldBe(CorrectionStatus.Executed);
        executed.Approvals.Single().ApproverId.ShouldBe(ApproverId);
        TargetDatabaseFactory.Scalar(BillingPath, "SELECT COUNT(*) FROM Invoices").ShouldBe(3L);
    }

    [Fact]
    public async Task Requesters_cannot_approve_their_own_requests()
    {
        var preview = await AsUserAsync(ApproverId, () => Corrections.PrepareRecordChangeAsync(BillingContextId, new PrepareRecordChangeInput
        {
            TableId = InvoicesTableId,
            Operation = CorrectionOperationType.Delete,
            Key = new() { ["InvoiceNo"] = "INV-2", ["Line"] = "1" },
            IncidentReference = "INC-10",
            Justification = "Cleanup"
        }));
        await AsUserAsync(ApproverId, () => Corrections.SubmitAsync(preview.Request.Id, new SubmitCorrectionInput { Confirmed = true, ConfirmationCode = "BILLING-PROD" }));

        var ex = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(ApproverId, () => Approvals.ApproveAsync(preview.Request.Id, new ReviewCorrectionInput())));
        ex.Code.ShouldBe(SupportalErrorCodes.CorrectionSelfApproval);
    }

    [Fact]
    public async Task Rejected_requests_cannot_be_executed()
    {
        var preview = await AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(BillingContextId, new PrepareRecordChangeInput
        {
            TableId = InvoicesTableId,
            Operation = CorrectionOperationType.Delete,
            Key = new() { ["InvoiceNo"] = "INV-2", ["Line"] = "1" },
            IncidentReference = "INC-11",
            Justification = "Cleanup"
        }));
        await AsUserAsync(EngineerId, () => Corrections.SubmitAsync(preview.Request.Id, new SubmitCorrectionInput { Confirmed = true, ConfirmationCode = "BILLING-PROD" }));
        var rejected = await AsUserAsync(ApproverId, () => Approvals.RejectAsync(preview.Request.Id, new ReviewCorrectionInput { Comment = "Not a duplicate" }));
        rejected.Status.ShouldBe(CorrectionStatus.Rejected);

        await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Corrections.ExecuteAsync(preview.Request.Id,
            new ExecuteCorrectionInput { Confirmed = true, ConfirmationCode = "BILLING-PROD" })));
        TargetDatabaseFactory.Scalar(BillingPath, "SELECT COUNT(*) FROM Invoices").ShouldBe(4L);
    }

    [Fact]
    public async Task Approval_is_void_when_the_context_configuration_changes()
    {
        var preview = await AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(BillingContextId, new PrepareRecordChangeInput
        {
            TableId = InvoicesTableId,
            Operation = CorrectionOperationType.Delete,
            Key = new() { ["InvoiceNo"] = "INV-2", ["Line"] = "1" },
            IncidentReference = "INC-12",
            Justification = "Cleanup"
        }));
        await AsUserAsync(EngineerId, () => Corrections.SubmitAsync(preview.Request.Id, new SubmitCorrectionInput { Confirmed = true, ConfirmationCode = "BILLING-PROD" }));
        await AsUserAsync(ApproverId, () => Approvals.ApproveAsync(preview.Request.Id, new ReviewCorrectionInput()));

        // An administrator points the context at another secret after approval.
        await AsUserAsync(AdminId, async () =>
        {
            var contexts = GetRequiredService<IDatabaseContextAppService>();
            var current = await contexts.GetAsync(BillingContextId);
            await contexts.UpdateAsync(BillingContextId, new CreateUpdateDatabaseContextDto
            {
                Code = current.Code,
                Name = current.Name,
                ApplicationName = current.ApplicationName,
                Environment = current.Environment,
                ProviderType = current.ProviderType,
                ServerIdentifier = current.ServerIdentifier,
                DatabaseName = current.DatabaseName,
                ReadSecretReference = "config:billing-read",
                WriteSecretReference = "config:crm-write",
                MaxAffectedRecords = 5
            });
            return true;
        });

        var ex = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Corrections.ExecuteAsync(preview.Request.Id,
            new ExecuteCorrectionInput { Confirmed = true, ConfirmationCode = "BILLING-PROD" })));
        ex.Code.ShouldBeOneOf(SupportalErrorCodes.ContextConfigurationChanged, SupportalErrorCodes.CorrectionApprovalInvalidated);
        TargetDatabaseFactory.Scalar(BillingPath, "SELECT COUNT(*) FROM Invoices").ShouldBe(4L);
    }

    [Fact]
    public async Task Insert_and_delete_on_a_development_table()
    {
        var insert = await AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(CrmContextId, new PrepareRecordChangeInput
        {
            TableId = CustomersTableId,
            Operation = CorrectionOperationType.Create,
            Values = new() { ["Name"] = "Frank New", ["Status"] = "PENDING", ["Email"] = "frank@example.com" },
            IncidentReference = "INC-20",
            Justification = "Onboarding"
        }));
        (await AsUserAsync(EngineerId, () => Corrections.SubmitAsync(insert.Request.Id, new SubmitCorrectionInput { Confirmed = true })))
            .Status.ShouldBe(CorrectionStatus.Executed);
        TargetDatabaseFactory.Scalar(CrmPath, "SELECT COUNT(*) FROM Customers WHERE Name = 'Frank New'").ShouldBe(1L);

        var delete = await AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(CrmContextId, new PrepareRecordChangeInput
        {
            TableId = CustomersTableId,
            Operation = CorrectionOperationType.Delete,
            Key = new() { ["Id"] = "5" },
            IncidentReference = "INC-21",
            Justification = "GDPR erasure"
        }));
        delete.RequiresConfirmation.ShouldBeTrue();
        (await AsUserAsync(EngineerId, () => Corrections.SubmitAsync(delete.Request.Id, new SubmitCorrectionInput { Confirmed = true })))
            .Status.ShouldBe(CorrectionStatus.Executed);
        TargetDatabaseFactory.Scalar(CrmPath, "SELECT COUNT(*) FROM Customers WHERE Id = 5").ShouldBe(0L);
    }

    [Fact]
    public async Task Kill_switches_block_every_write()
    {
        var safety = GetRequiredService<ISafetyAppService>();
        var settings = await AsUserAsync(AdminId, () => safety.GetAsync());

        settings.EmergencyReadOnly = true;
        await AsUserAsync(AdminId, () => safety.UpdateAsync(settings));
        var readOnly = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(CrmContextId,
            UpdateCustomer(CustomersTableId, "1", new() { ["Status"] = "BLOCKED" }))));
        readOnly.Code.ShouldBe(SupportalErrorCodes.EmergencyReadOnly);

        settings.EmergencyReadOnly = false;
        settings.WritesEnabled = false;
        await AsUserAsync(AdminId, () => safety.UpdateAsync(settings));
        var disabled = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(CrmContextId,
            UpdateCustomer(CustomersTableId, "1", new() { ["Status"] = "BLOCKED" }))));
        disabled.Code.ShouldBe(SupportalErrorCodes.WritesDisabledGlobally);

        settings.WritesEnabled = true;
        await AsUserAsync(AdminId, () => safety.UpdateAsync(settings));
        await AsUserAsync(AdminId, () => GetRequiredService<IDatabaseContextAppService>().DisableWritesAsync(CrmContextId, new ChangeContextStateInput { Comment = "Incident INC-1" }));
        var contextOff = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(CrmContextId,
            UpdateCustomer(CustomersTableId, "1", new() { ["Status"] = "BLOCKED" }))));
        contextOff.Code.ShouldBe(SupportalErrorCodes.WritesDisabledForContext);

        // Reads keep working during the incident.
        var rows = await AsUserAsync(EngineerId, () => GetRequiredService<DataExplorer.IDataExplorerAppService>()
            .GetRecordsAsync(CrmContextId, CustomersTableId, new DataExplorer.GetRecordsInput()));
        rows.TotalCount.ShouldBe(5);
        TargetDatabaseFactory.Scalar(CrmPath, "SELECT Status FROM Customers WHERE Id = 1").ShouldBe("ACTIVE");
    }

    [Fact]
    public async Task Kill_switch_also_stops_already_approved_requests()
    {
        var preview = await AsUserAsync(EngineerId, () => Corrections.PrepareRecordChangeAsync(BillingContextId, new PrepareRecordChangeInput
        {
            TableId = InvoicesTableId,
            Operation = CorrectionOperationType.Delete,
            Key = new() { ["InvoiceNo"] = "INV-2", ["Line"] = "1" },
            IncidentReference = "INC-13",
            Justification = "Cleanup"
        }));
        await AsUserAsync(EngineerId, () => Corrections.SubmitAsync(preview.Request.Id, new SubmitCorrectionInput { Confirmed = true, ConfirmationCode = "BILLING-PROD" }));
        await AsUserAsync(ApproverId, () => Approvals.ApproveAsync(preview.Request.Id, new ReviewCorrectionInput()));

        var safety = GetRequiredService<ISafetyAppService>();
        var settings = await AsUserAsync(AdminId, () => safety.GetAsync());
        settings.EmergencyReadOnly = true;
        await AsUserAsync(AdminId, () => safety.UpdateAsync(settings));

        var ex = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Corrections.ExecuteAsync(preview.Request.Id,
            new ExecuteCorrectionInput { Confirmed = true, ConfirmationCode = "BILLING-PROD" })));
        ex.Code.ShouldBe(SupportalErrorCodes.EmergencyReadOnly);
        TargetDatabaseFactory.Scalar(BillingPath, "SELECT COUNT(*) FROM Invoices").ShouldBe(4L);
        (await AsUserAsync(EngineerId, () => Corrections.GetAsync(preview.Request.Id))).Status.ShouldBe(CorrectionStatus.Approved);
    }
}
