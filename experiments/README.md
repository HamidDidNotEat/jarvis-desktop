# Experiments: the risky parts, tested first

Small test programs from 2026-12-25. They answer questions before the real app is built. None of them changes a Windows setting. The results and what they mean are in `..\..\APP-BRIEF.md`, part 19.

| Folder | Question | Answer in one line |
|---|---|---|
| `pictures` | Which window pictures stay live? | All of them under our canvas window, except minimized ones and ones fully behind another normal window |
| `settings` | Can we save, change and put back settings without losing anything? | Yes, also when the program is killed at any moment |
| `meter` | Can the app measure its own impact, cheaply and honestly? | Yes, same numbers as `measure-impact.ps1`, almost no cost |
| `results` | Pictures and numbers of the test runs | |

**Building:** needs the .NET 10 SDK, nothing else (no packages).
`dotnet build <folder> -c Release --artifacts-path <somewhere outside the project>`

**Running**
- `pictures inventory` counts the real windows and shows nothing. `pictures test --out <folder>`, `strips`, `colors` and `many` open test windows for up to 2.5 minutes. They stop when someone uses the PC (except `colors`, 3 seconds)
- `settings check --catalogue ..\..\app-data\windows-settings.json` and `settings dry-run ... --presets settings\presets.json --preset light` only read. `settings selftest ... --work <empty folder>` works in a private registry file
- `settings\restore.ps1 -Folder <folder with my-windows.json>` shows what it would put back. With `-Do` it does it
- `meter --seconds 30`

**Who wrote what:** Codex wrote the first version of `meter`. It read the graphics numbers from the wrong place in memory; that is fixed. The rest is by Claude. `settings\Engine.cs` and `restore.ps1` are meant to move into the real app.
