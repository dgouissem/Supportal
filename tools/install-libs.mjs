// Copies client libraries into wwwroot/libs, like `abp install-libs` does, for environments where the ABP CLI
// is not available. Reads every abp.resourcemapping.js under node_modules.
// Usage: node tools/install-libs.mjs <project dir>   (run `npm install` in that directory first)
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';

const projectDir = path.resolve(process.argv[2] ?? '.');
const nodeModules = path.join(projectDir, 'node_modules');
const libs = path.join(projectDir, 'wwwroot', 'libs');
const require = createRequire(import.meta.url);

if (!fs.existsSync(nodeModules)) {
  console.error(`No node_modules in ${projectDir}. Run npm install there first.`);
  process.exit(1);
}

function packageDirs() {
  const result = [];
  for (const entry of fs.readdirSync(nodeModules)) {
    const full = path.join(nodeModules, entry);
    if (entry.startsWith('@')) {
      for (const sub of fs.readdirSync(full)) result.push(path.join(full, sub));
    } else {
      result.push(full);
    }
  }
  return result;
}

const resolve = p => p.replace('@node_modules', nodeModules).replace('@libs', libs);
let copied = 0;

for (const dir of packageDirs()) {
  const mappingFile = path.join(dir, 'abp.resourcemapping.js');
  if (!fs.existsSync(mappingFile)) continue;
  const { mappings = {} } = require(mappingFile);
  for (const [source, destination] of Object.entries(mappings)) {
    const src = resolve(source);
    const dest = resolve(destination);
    const globIndex = src.search(/[*?[]/);
    if (globIndex < 0) {
      if (!fs.existsSync(src)) continue;
      const target = destination.endsWith('/') ? path.join(dest, path.basename(src)) : dest;
      fs.mkdirSync(path.dirname(target), { recursive: true });
      fs.cpSync(src, target, { recursive: true });
      copied++;
      continue;
    }
    const base = src.slice(0, src.lastIndexOf('/', globIndex) + 1);
    for (const match of fs.globSync(src)) {
      if (fs.statSync(match).isDirectory()) continue;
      const target = path.join(dest, path.relative(base, match));
      fs.mkdirSync(path.dirname(target), { recursive: true });
      fs.copyFileSync(match, target);
      copied++;
    }
  }
}

console.log(`Copied ${copied} file(s) into ${path.relative(process.cwd(), libs) || libs}.`);
