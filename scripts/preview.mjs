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
const files = ['ChatLine.cs', 'ChatSession.cs', 'ChatText.cs'];
for (const area of ['YouTube', 'Replay', 'Overlay'])
  for (const name of fs.readdirSync(path.join(root, area)))
    if (name.endsWith('.cs')) files.push(path.join(area, name));

for (const item of fs.readdirSync(folder))
  if (item.endsWith('.cs') && !files.some(file => path.basename(file) === item))
    fs.unlinkSync(path.join(folder, item));

for (const file of files) {
  let code = fs.readFileSync(path.join(root, file), 'utf8');
  if (/^namespace [\w.]+;$/m.test(code))
    code = code.replace(/^namespace ([\w.]+);$/m, 'namespace $1\n{') + '\n}\n';
  fs.writeFileSync(path.join(folder, path.basename(file)), code);
}
for (const file of ['WebFixture.cs', 'ReplayFixture.cs', 'Editor/ChatPreview.cs', 'Editor/TabMotionPreview.cs', 'Editor/LivePreview.cs', 'Editor/ChannelPreview.cs', 'Editor/CombinedPreview.cs'])
  fs.copyFileSync(path.join(root, 'Tests', file), path.join(target, 'Editor', path.basename(file)));
