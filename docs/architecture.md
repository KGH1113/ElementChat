# Architecture

ElementChat is a Unity Mod Manager mod that adds a YouTube live chat element to the Element overlay.
The mod is the project in `ElementChat/`, and its tests are the one beside it, `ElementChat.Tests/`.
`ElementChat.Launcher/` and `ElementChat.Updater/` are what UMM starts it through ([Updates](#updates)).
A folder's path is its namespace (`ElementChat/YouTube/LiveChat` is `ElementChat.YouTube.LiveChat`), with
one top-level type per file, named after it (`ChatPalette.cs` is the other half of `ChatSettings`). Only
`Updates/ModIdentity` has another namespace, the one Element's shared sources look in. File base names are
unique, because the Unity preview copies the sources flat.

## Folders and what each may know

In `ElementChat/`:

| Folder | Holds | May know |
| --- | --- | --- |
| `Main.cs` | UMM's entry, `ElementChat.Main.Load`; forwards UMM's callbacks | `Bootstrap`, `Updates` |
| `Bootstrap/` | `ChatMod` (composition root), `ChatPreferences`, `OverlayPlacement` | everything it connects |
| `Chat/` | what a chat is: lines, connection state, text filter | no other folder |
| `Session/` | which chat is shown now, and the ports it needs | `Chat`, `YouTube` |
| `YouTube/Web/` | bounded, cancellable requests to youtube.com | `Chat` |
| `YouTube/Channels/` | a channel's live streams and following them | `Chat`, `Web` |
| `YouTube/LiveChat/` | one stream's chat: reading, polling, push | `Chat`, `Web`, `Channels` |
| `Updates/` | this mod's name and address for the shared launcher, the update switch, UMM's panel | no other folder |
| `Replay/` | chat in TUFReplay's replays | `Chat`, `Session`'s `IChatReplay` |
| `Overlay/` | the element in the game: `Settings`, `Look`, `Feed`, `Body` | `Chat`, `Session` |
| `Editing/` | the editing screen and toolbar: `Window`, `Inspector`, `Connection` | `Chat`, `Session`, `Overlay`, `YouTubeInput` |

In `Overlay/`, `Settings` holds what is saved and the looks that write it, `Look` turns settings into
sizes, colors and words, `Feed` picks the messages and puts them on rows without drawing, and `Body`
reads the chat once a frame (`ChatPoll`) and draws the rows.

`Overlay/ChatElement` is the one type in `Overlay` that knows `Editing`: ElementKit asks the element for
its editor and toolbar. Only `Bootstrap` knows `Replay` and creates `YouTubeApi` and `ChannelDirectory`.
`ArchitectureTests` in `ElementChat.Tests/Bootstrap/` reads the sources and fails on a reference this
table forbids, so change the two together.

`Editing/ChatChrome` holds the colors and bar controls of the editing screen.

In `Editing/Connection`, what the panel holds and does (`ConnectionForm`, `ConnectionCommands`,
`ConnectionText`, `ConnectionRules`) needs no view and is tested in `ElementChat.Tests/Editing/`; the rest
are small views that read it.

Tests follow the same folders in `ElementChat.Tests/`; its `Support` holds asserts and fixtures, and its
`Editor` the Unity previews. The previews compile every source folder except `Bootstrap/` and `Updates/`,
which need UnityModManager, ElementKit's generated settings and Element's launcher sources; they check them
through the built DLL.

## Seams

- `IChatSession` is what the element and its editor read and ask. ElementKit makes the element without
  arguments, so they read it from `CurrentChat.Session`. `ChatMod` sets it; while the mod is off it is
  `IdleChatSession.Instance`, so nothing checks for null.
- `ChatSession` takes its parts in its constructor: `IChatPreferences`, `IChatReplay`, whether an
  overlay is placed, and factories for `IChannelDirectory` and `IYouTubeApi`. `Tick` drives it and
  `Dispose` ends it. Tests make their own.
- `ChatReplay` is the session's `IChatReplay` and holds the parts of `Replay/` together:
  `ReplayConnection` (finding and registering with ReplayApi), `ReplayRecorder` (what goes into a
  run, built by `ReplayEncoder`), `ReplayPlayer` (the chat at the replay's time) and
  `ReplayProvider` (the methods TUFReplay calls by name). The recorder writes through `IReplayRun`,
  so it and the player are tested without TUFReplay.
- `ChatSession` holds the parts together and orders the steps of a tick: `RememberedChannel` (the saved
  channel), `ChatConnections` (the shown connection, the next one and the handover), `FollowedChannel`
  (what the channel follower decides, applied to them), `PlacementPause` (stop when unseen, resume) and
  `ChatSnapshot` (the rows and clock the element reads, live or replayed). `Publish` lets a preview show
  rows without a connection.
- Placement changes are not part of `IChatSession`: only `ChatMod` tells the session about them.
- `IYouTubeApi` is one stream's chat as a source of pages. The source decides how to wait for the next
  one (a push notification or the page's interval, on the caller's clock) and reports whether push is
  ready, so `ChatPoller` and `ChatConnection` never ask which source they have.

## Updates

UMM starts `ElementChat.Launcher`, which picks a version folder, updates it and calls `Main.Load` in it
([auto-update.md](auto-update.md), Korean). `ElementChat.Launcher/` and `ElementChat.Updater/` compile
Element's sources with this mod's `ModIdentity`, so there is nothing of their own to change here.

- UMM's entry then names the launcher's assembly, where Element would find no elements. `ModEntryAssembly`
  points it at the mod.
- `Info.json` says which ElementKit the build needs (`ElementKit`). `ManifestTests` holds it against the DLL,
  and the release manifest carries it, so a copy beside an older Element waits.
- `Main.Load` must succeed without Element. A failed start marks the version as broken for good.

## Contracts that must not change

- `ElementChat.Main.Load`, the element
  `[Element("youtube-chat", "YouTube 실시간 채팅", "YouTube live chat", Scales = true)]`, and the ReplayApi
  provider ID `ElementChat`.
- The PlayerPrefs keys `ElementChat.SaveChatInReplays` and `ElementChat.AutoChannel`, and the stored
  channel value `source|channelId`.
- The names of `ChatSettings`' public fields, its `palette` serialization and its `Format` migration. `Rows` and
  `TwoLines` are only read from saves before format 2, and become `Height` and `Lines`.
- The names and members of `ReplayPage`, `ReplayLine`, `ReplayDelta` and `ReplayExpiry`: saved replays
  find events by class name.
- A steady `Tick`, `Display` and feed read allocate nothing on the game thread, and cancelling HTTP never
  runs on Unity's thread.
- What an older launcher and updater expect of a new release ([auto-update.md](auto-update.md)).
- ElementKit and ElementUI are referenced with `Private="false"`, the mod loads without TUFReplay, and
  `Info.json` and the project have the same version.
