# Reference screenshot inventory

The 19 source images were unavailable for side-by-side inspection. This inventory maps the supplied text descriptions to the Preview 6 implementation. Compare each reference with a Windows capture before closing [P01](BACKLOG.md). No reference credentials, addresses, commands or wallpapers are included.

| Reference | Spec-established layout/features | Implementation / remaining review |
|---|---|---|
| 1 | Sidebar, toolbar, grouped cards, previews, star and ellipsis | Native cards with PC Connection badge, encrypted optional preview or illustration, favorite, actions and status |
| 2 | Alternate connection library view | Grid/list, Ctrl+F search, sort direction, group state and keyboard selection |
| 3 | PC editor General with PC/credentials above tabs | Four-tab editor, General fields; session mouse swapping unavailable |
| 4 | Display settings | Automatic and fixed resolution, scaling, resize and full screen. All-monitor preview needs physical testing. Remote DPI unavailable. |
| 5 | Devices & Audio | Clipboard off/bidirectional, sound, printer/smart-card/mic requests; camera unavailable |
| 6 | Folders table and switch | Layout preserved with disabled explanation; exact folder/read-only enforcement open |
| 7 | General and reusable credential selector | Ask when required / saved profiles / add; gateway bypass conditional |
| 8 | Settings General | Local diagnostics policy; unsupported proxy/UDP controls explained |
| 9 | General continuation | Cloud/media options deferred; no fake Teams/Shortpath implementation |
| 10 | Personalization | Grid, card size, tray, opt-in encrypted previews and Clear previews. Cloud categories deferred. |
| 11 | Full Screen Mode | Always-visible toolbar and keyboard return; system/auto-hide parity pending |
| 12 | Notifications | Local tips, dismissible notices and optional GitHub release checks at startup |
| 13 | Keyboard | Windows/Alt routing, normal Ctrl input and optional Quick Launcher shortcut. No individual interception switches. |
| 14 | Resolution presets | First part of 23 documented presets; add/remove validation |
| 15 | Resolution continuation | Remaining documented presets and restore; existing PCs retain dimensions |
| 16 | Credential manager | Metadata + vault-backed create/edit; masked password; blank preserves existing password |
| 17 | Credential editing | Stable references, explicit clear and confirmed deletion; vault primitive passed; editor flows and image comparison pending |
| 18 | Gateway manager | Labeled RD Gateway metadata/credentials; remove-to-direct confirmation; remote gateway proof pending |
| 19 | Group manager | Saved Devices protected, custom create/rename/delete/reorder; delete preserves PCs |

See [Devices](images/library.png), [List](images/list.png) and [Add PC](images/editor.png) captured on Windows with fictional data. No personal test library was used.

The nine reference settings categories retain their order. About follows Groups and shows the current build and download controls. Settings includes back and forward navigation.

## SessionDock design choices

- A teal underline and a text label indicate an authenticated session.
- The context menu offers connect or focus, one-time credentials when idle, edit, duplicate, favorite, move, export and delete.
- View Options contains group/card-size preferences.
- New PCs default to prompted credentials, no gateway, automatic sizing, reconnect on, bidirectional clipboard and local audio. Microphone, camera, printer, smart card, folder sharing and preview storage start off.
- Cloud Apps is an explanatory empty state. Native Windows titlebars, Segoe UI and original geometric fallback art replace platform-specific artwork.

Full reference comparison, display scaling and accessibility review remain open.
