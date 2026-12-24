import fs from 'node:fs';
import path from 'node:path';

// Match Element's preview harness. Unity 6's compiler needs block namespaces.
// Use the real sources, only leaving out UMM's entry point.
const [root, target] = process.argv.slice(2);
// The headless Editor's Screen remains at 640x480 even with a larger camera.
// Pass the real viewport to the same frame constructor in this disposable copy.
const host = path.join(target, 'ModEditorScreen.cs');
const source = fs.readFileSync(host, 'utf8');
if (!source.includes('header: false')) throw new Error('No mod editor viewport hook');
fs.writeFileSync(host, source.replace('header: false', 'viewport: ChatViewport.Size, header: false'));
const preview = path.join(target, 'ModPreview.cs');
const scale = 'ScreenScale(Screen.width, Screen.height)';
const previewSource = fs.readFileSync(preview, 'utf8');
if (!previewSource.includes(scale)) throw new Error('No preview scale hook');
fs.writeFileSync(preview, previewSource.replace(scale,
  'ScreenScale(ChatViewport.Size?.x ?? Screen.width, ChatViewport.Size?.y ?? Screen.height)'));
fs.writeFileSync(path.join(target, 'ChatViewport.cs'),
  'internal static class ChatViewport { internal static UnityEngine.Vector2Int? Size { get; set; } }\n');
const folder = path.join(target, 'ElementChat');
fs.mkdirSync(folder, {recursive: true});
// Every source of the mod, so a new or moved file needs no list here. Main.cs, Bootstrap/
// and Updates/ stay out: they need UnityModManager, the Kit's generated settings and the
// launcher's sources, which this project has not. The preview starts the built DLL instead.
const skipped = ['Main.cs', 'Bootstrap', 'Updates', 'bin', 'obj'];
const sources = dir => fs.readdirSync(path.join(root, dir), {recursive: true})
  .filter(name => name.endsWith('.cs'))
  .map(name => path.join(dir, name));
const files = sources('ElementChat').filter(file => !skipped.includes(file.split(path.sep)[1]));
const editor = [...sources('ElementChat.Tests/Support'), ...sources('ElementChat.Tests/Editor')];

// The Unity project takes the files flat.
const names = new Map();
for (const file of [...files, ...editor]) {
  const other = names.get(path.basename(file));
  if (other) throw new Error(`Two source files share a name: ${other} and ${file}`);
  names.set(path.basename(file), file);
}

function copy(file, into) {
  let code = fs.readFileSync(path.join(root, file), 'utf8');
  if (/^namespace [\w.]+;$/m.test(code))
    code = code.replace(/^namespace ([\w.]+);$/m, 'namespace $1\n{') + '\n}\n';
  fs.writeFileSync(path.join(into, path.basename(file)), code);
}

for (const item of fs.readdirSync(folder))
  if (item.endsWith('.cs') && !files.some(file => path.basename(file) === item))
    fs.unlinkSync(path.join(folder, item));

for (const file of files) copy(file, folder);
for (const file of editor) copy(file, path.join(target, 'Editor'));
