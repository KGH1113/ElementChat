// The scenarios of update-check, each with a Mods folder and a release server of its own, all at once.
// run.sh builds what they need and starts this.
import { execFile, execFileSync } from 'node:child_process';
import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import { promisify } from 'node:util';
import { layOut, pack, readJson, writeJson } from '../package.mjs';

const [mod, build, mono, managed, ...only] = process.argv.slice(2);
const run = promisify(execFile);
const work = path.join(build, 'update-check');
const { Version: built } = readJson(path.join(build, mod, 'Info.json'));
const runtime = path.join(build, mod, 'Runtime', 'versions', built);

// A player's Mods folder, the releases it can reach, and starting the game with it.
class Game {
  constructor(name) {
    this.folder = path.join(work, 'games', name);
    this.mod = path.join(this.folder, 'Mods', mod);
    this.asked = [];
  }

  // GitHub's addresses: releases/latest/download/<manifest> and releases/download/v<version>/<package>.
  async open() {
    this.server = http.createServer((request, response) => {
      this.asked.push(request.url);
      const file = path.join(this.folder, request.url);
      if (!fs.existsSync(file)) return response.writeHead(404).end();
      response.writeHead(200, { 'Content-Length': fs.statSync(file).size });
      fs.createReadStream(file).pipe(response);
    });
    await new Promise((resolve) => this.server.listen(0, '127.0.0.1', resolve));
    this.source = `http://127.0.0.1:${this.server.address().port}/releases/`;
  }

  close() {
    this.server.closeAllConnections();
    return new Promise((resolve) => this.server.close(resolve));
  }

  // Installs the package as it was built and publishes it, the way a player who just downloaded it has it.
  async install() {
    this.publish(build, built);
    execFileSync('unzip', ['-qo', this.packageOf(built), '-d', path.dirname(this.mod)]);
    this.prefer({});
  }

  // A later release of the same files. A broken one names an entry that isn't there, so it doesn't start.
  release(version, { broken = false } = {}) {
    const info = { ...readJson(path.join(runtime, 'Info.json')), Version: version };
    if (broken) info.EntryMethod = `${mod}.Main.Missing`;
    const files = fs.readdirSync(runtime).filter((file) => file.endsWith('.dll'));
    const folder = path.join(this.folder, `v${version}`);
    layOut(path.join(folder, mod), info, files.map((file) => path.join(runtime, file)));
    pack(path.join(folder, mod), folder);
    this.publish(folder, version);
  }

  publish(folder, version) {
    const manifest = path.join(this.folder, 'releases', 'latest', 'download', `${mod}.update.json`);
    fs.cpSync(path.join(folder, `${mod}.update.json`), manifest);
    fs.cpSync(path.join(folder, `${mod}-macos.zip`), this.packageOf(version));
  }

  packageOf(version) {
    return path.join(this.folder, 'releases', 'download', `v${version}`, `${mod}-macos.zip`);
  }

  prefer(preferences) {
    writeJson(path.join(this.mod, 'UpdateSettings.json'), {
      AutomaticUpdates: true,
      Source: this.source,
      ...preferences,
    });
  }

  // One start of the game, to the moment the mod is loaded.
  async start() {
    this.asked.length = 0;
    const { stdout, stderr } = await run(
      mono,
      ['--config', path.join(work, 'mono.config'), path.join(work, 'launch', 'Launch.dll'),
        path.join(work, 'umm'), managed, this.mod],
      { env: { ...process.env, MONO_PATH: managed } },
    );
    this.log = stdout + stderr;
    return JSON.parse(stdout.split('\n').findLast((line) => line.startsWith('STARTED '))?.slice(8) ?? 'null');
  }

  get info() { return readJson(path.join(this.mod, 'Info.json')); }
  get state() { return readJson(path.join(this.mod, 'Runtime', 'state.json')); }
  get versions() { return fs.readdirSync(path.join(this.mod, 'Runtime', 'versions')).sort().join(); }
  get files() { return fs.readdirSync(this.mod).sort().join(); }
  get downloaded() { return this.asked.some((url) => url.endsWith('.zip')); }

  check(ok, what, seen) {
    if (ok) return;
    const log = (this.log ?? '').split('\n').slice(0, 12).join('\n  ');
    throw new Error(`${what}\n  seen: ${JSON.stringify(seen)}\n  ${log}`);
  }

  // The start ran `version` and reported `outcome` (an error by its kind).
  ran(start, version, outcome, what) {
    const from = path.join(this.mod, 'Runtime', 'versions', version, `${mod}.dll`);
    const said = start?.report?.Error ?? start?.report?.Outcome;
    this.check(start?.loaded && start.version === version && start.assembly === from && said === outcome, what, start);
  }
}

const scenarios = {
  async 'an old install takes the new version, and that one the next'(game) {
    // Before there was a launcher the DLL was at the root, with UMM's copy beside it.
    fs.mkdirSync(game.mod, { recursive: true });
    for (const file of [`${mod}.dll`, `${mod}.dll.14411.cache`, 'Info.json']) {
      fs.writeFileSync(path.join(game.mod, file), 'old');
    }
    await game.install();
    let start = await game.start();
    game.ran(start, built, 'up-to-date', 'the version as it was built starts');
    game.check(start.name.endsWith('[Needs Element]</color>'), 'and says that Element is missing here', start.name);
    game.check(game.files === 'Info.json,Runtime,UpdateSettings.json', 'nothing of the old install stays', game.files);
    game.check(!game.downloaded, 'and the latest version is not downloaded again', game.asked);

    game.release('9.0.1');
    game.ran(await game.start(), '9.0.1', 'updated', 'a newer release starts in the same start');
    const { Current, Previous, Trial } = game.state;
    game.check(Current === '9.0.1' && Previous === built && Trial === null, 'and is recorded', game.state);
    game.check(
      game.info.AssemblyName === `Runtime/launchers/9.0.1/${mod}.Launcher.dll` && game.info.LoadAfter[0] === 'Element',
      'UMM starts its launcher next, after Element', game.info,
    );
    game.ran(await game.start(), '9.0.1', 'up-to-date', 'which starts it');
    game.check(game.versions === [built, '9.0.1'].sort().join(), 'the version before stays for a rollback', game.versions);
  },

  async 'a version that does not start is rolled back and left out'(game) {
    await game.install();
    game.release('9.0.1', { broken: true });
    const failed = await game.start();
    game.check(!failed.loaded && failed.name.includes('restart the game'), 'it asks for a restart', failed);
    game.check(game.state.Failed.join() === '9.0.1' && game.versions === built, 'and goes back', game.state);
    game.ran(await game.start(), built, 'skipped', 'the next start runs the version before');
    game.check(!game.downloaded, 'and does not download the other again', game.asked);
    game.release('9.0.2');
    game.ran(await game.start(), '9.0.2', 'updated', 'the release after it is taken');
  },

  async 'offline it starts as it is'(game) {
    await game.install();
    await game.close();
    const start = await game.start();
    game.ran(start, built, 'network', 'no answer starts the running version');
    game.check(start.milliseconds < 6000, 'within the time the manifest gets', start.milliseconds);
  },

  async 'a package that is not the one published is refused'(game) {
    await game.install();
    game.release('9.0.1');
    const bytes = fs.readFileSync(game.packageOf('9.0.1'));
    bytes[5000] ^= 255;
    fs.writeFileSync(game.packageOf('9.0.1'), bytes);
    game.ran(await game.start(), built, 'damaged', 'the running version stays');
    const left = fs.readdirSync(path.join(game.mod, 'Runtime')).sort().join();
    game.check(left === 'launchers,state.json,versions' && game.versions === built, 'and nothing of it is kept', left);
  },

  async 'updates switched off and local installs stay'(game) {
    await game.install();
    game.release('9.0.1');
    game.prefer({ AutomaticUpdates: false });
    game.ran(await game.start(), built, 'off', 'a player who turned updates off keeps the version');
    game.prefer({});
    fs.writeFileSync(path.join(game.mod, 'Runtime', 'versions', built, '.development'), '');
    game.ran(await game.start(), built, 'development', 'and so does one from ./scripts/run.sh install');
    game.check(game.asked.length === 0, 'without asking for releases', game.asked);
  },
};

const chosen = Object.entries(scenarios).filter(([name]) => only.every((part) => name.includes(part)));
if (chosen.length === 0) {
  console.error(`No scenario has ${only.join(' and ')} in its name:\n  ${Object.keys(scenarios).join('\n  ')}`);
  process.exit(2);
}
const results = await Promise.all(
  chosen.map(async ([name, scenario], index) => {
    const game = new Game(String(index + 1));
    await game.open();
    try {
      await scenario(game);
      console.log(`PASS  ${name}`);
      return true;
    } catch (error) {
      console.error(`FAIL  ${name}: ${error.message}\n  in ${path.relative(process.cwd(), game.folder)}`);
      return false;
    } finally {
      if (game.server.listening) await game.close();
    }
  }),
);
process.exit(results.every(Boolean) ? 0 : 1);
