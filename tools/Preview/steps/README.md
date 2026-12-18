# Preview steps

One step per line, run after the character is loaded; `#` starts a comment. Each step waits 20 frames after it.

| Step | What it does |
| --- | --- |
| `shot <name>` | Screenshot to `<name>.png` |
| `button <text>` | Presses the first visible button with that text |
| `option <shown> > <entry>` | In the visible dropdown showing `<shown>` (`*`: any that has the entry), picks `<entry>` |
| `press <node name>` | Presses the first node with that name: a Godot button, or the game's own `Pressed` event |
| `click <x> <y>` | A left click at those window coordinates (1600x900) |
| `rclick <x> <y>` | The same with the right button (context menus) |
| `scroll <x> <y> <ticks>` | Mouse wheel at that point (positive: down) |
| `key <Godot key>` | Presses and releases a key (`Enter`, `Escape`, ...) |
| `type <text>` | Types text into the focused field |
| `tree [node name]` | Writes the visible controls with their rectangles to `tree.txt`, to find names and coordinates |
| `place <node name> <x> <y>` | Moves a control there: menus the game opens at the real mouse land off-screen in the preview |
| `wait <frames>` | Waits |
| `quit` | Stops here |
