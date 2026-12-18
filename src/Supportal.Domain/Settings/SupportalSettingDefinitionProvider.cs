using Supportal.Corrections;
using Supportal.Safety;
using Volo.Abp.Settings;

namespace Supportal.Settings;

public class SupportalSettingDefinitionProvider : SettingDefinitionProvider
{
    public override void Define(ISettingDefinitionContext context)
    {
        context.Add(
            new SettingDefinition(SupportalSettingNames.EmergencyReadOnly, "false", isVisibleToClients: true),
            new SettingDefinition(SupportalSettingNames.WritesEnabled, "true", isVisibleToClients: true),
            new SettingDefinition(SupportalSettingNames.IncidentReferenceRegex, CorrectionConsts.DefaultIncidentReferenceRegex, isVisibleToClients: true),
            new SettingDefinition(SupportalSettingNames.GlobalMaxAffectedRecords, "100", isVisibleToClients: true)
        );
    }
}
