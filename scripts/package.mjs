// Lays the built mod out the way a player installs it and packs it for a release (docs/auto-update.md):
//   build/<mod>/                             Info.json, Runtime/{state.json,launchers/<v>/,versions/<v>/}
//   build/<mod>-macos.zip, -windows.zip      the same files twice: the updater asks for its system's name
//   build/<mod>.update.json                  what the updater reads first
// node scripts/package.mjs <mod>             after a build
import { execFileSync } from 'node:child_process';
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

export const readJson = (file) => JSON.parse(fs.readFileSync(file, 'utf8'));

export function writeJson(file, value) {
  fs.mkdirSync(path.dirname(file), { recursive: true });
  fs.writeFileSync(file, `${JSON.stringify(value, null, 2)}\n`);
}

// A fresh install in `folder`, which is named after the mod. `info` is the mod's Info.json, `files` its DLLs.
export function layOut(folder, info, files) {
  const { Id: mod, Version: version } = info;
  const launcher = `Runtime/launchers/${version}/${mod}.Launcher.dll`;
  const home = path.join(folder, 'Runtime', 'versions', version);
  fs.rmSync(folder, { recursive: true, force: true });
  writeJson(path.join(home, 'Info.json'), info);
  for (const file of files) fs.copyFileSync(file, path.join(home, path.basename(file)));
  // UMM starts the launcher, which has the same entry in every mod that shares Element's, and the launcher starts
  // the version state.json names.
  writeJson(path.join(folder, 'Info.json'), {
    ...info,
    AssemblyName: launcher,
    EntryMethod: 'Element.Launcher.Entry.Load',
  });
  fs.cpSync(path.join(home, `${mod}.Launcher.dll`), path.join(folder, launcher));
  writeJson(path.join(folder, 'Runtime', 'state.json'), {
    SchemaVersion: 1,
    Current: version,
    Previous: null,
    Trial: null,
    Failed: [],
  });
}

// Packs that install for both systems into `out`, with the manifest that names the packages.
export function pack(folder, out) {
  const { Id: mod, Version: version, ElementKit: elementKit } = readJson(path.join(folder, 'Info.json'));
  const packages = {};
  for (const system of ['macos', 'windows']) {
    const asset = `${mod}-${system}.zip`;
    const zip = path.join(out, asset);
    fs.mkdirSync(out, { recursive: true });
    fs.rmSync(zip, { force: true });
    execFileSync('zip', ['-qrX', zip, mod], { cwd: path.dirname(folder) });
    execFileSync('unzip', ['-tq', zip]);
    packages[system] = {
      asset,
      bytes: fs.statSync(zip).size,
      sha256: crypto.createHash('sha256').update(fs.readFileSync(zip)).digest('hex'),
      runtimePath: `${mod}/Runtime/versions/${version}`,
    };
  }
  writeJson(path.join(out, `${mod}.update.json`), { schemaVersion: 1, version, elementKit, packages });
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const [mod] = process.argv.slice(2);
  const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
  const built = (project) => path.join(root, project, 'bin', 'Release');
  const out = path.join(root, 'build');
  layOut(
    path.join(out, mod),
    readJson(path.join(built(mod), 'Info.json')),
    [mod, `${mod}.Launcher`, `${mod}.Updater`].map((project) => path.join(built(project), `${project}.dll`)),
  );
  pack(path.join(out, mod), out);
  console.log(`Packed ${path.join(out, mod)}-{macos,windows}.zip`);
}
