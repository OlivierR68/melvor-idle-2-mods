# Nexus Mods pages

The text to paste on each mod's Nexus Mods page, one file per mod. Each file has the same parts, in the order of the
Nexus upload form:

| Part | Nexus field |
| --- | --- |
| **Name** | Mod name |
| **Version** | Version (the project's `<Version>`, as in the repository's README table) |
| **Summary** | Brief overview: plain text, at most 350 characters |
| **Description** | Detailed description: written here in Markdown; Nexus takes BBCode, so bold, lists and links need converting (`**x**` → `[b]x[/b]`, `- x` → `[list][*]x[/list]`, `[text](url)` → `[url=url]text[/url]`) |
| **Requirements** | Requirements tab |
| **File description** | The description of the uploaded zip |
| **Changelog** | Changelogs tab, newest first |

Screenshots for a mod's Images tab are in `img/<ModName>/`, cropped on the part they show, and the mod's page lists
them in upload order with a caption. They come from the preview copy (`tools/Preview`), with a hover where the feature
shows on hover.

The file to upload is `releases/<ModName>-<version>.zip`, made by `release.ps1`. When a mod gets a new version, update
its version, its changelog and anything its description says that changed.

| Mod | Page |
| --- | --- |
| Bank Swap | [BankSwap.md](BankSwap.md) |
| Collier's Pickaxe | [ColliersPickaxe.md](ColliersPickaxe.md) |
| Dynamic Drop Chances | [DynamicDropChance.md](DynamicDropChance.md) |
| Ntfy Me | [NtfyMe.md](NtfyMe.md) |
| Todo List | [TodoList.md](TodoList.md) |
