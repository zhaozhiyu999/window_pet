# WoX Desktop Pet

WoX Desktop Pet is a Windows desktop pet prototype. The first version focuses on
a lightweight local runtime: a transparent always-on-top WPF window, click-vs-drag
gesture handling, tray controls, uploaded pet photos, local settings, hover/click
pet reactions, and an optional DeepSeek-powered personality planner.

## Current MVP

- Transparent borderless floating pet window.
- Always-on-top desktop behavior.
- Drag to move without triggering click actions.
- Hover to pet: squish, blink, particles, and petting lines.
- Click to trigger cute actions and speech.
- Right-click menu and tray menu.
- Upload a local pet photo.
- Save position, size, name, and photo path under `%APPDATA%\WoXDesktopPet`.
- Random idle actions: jump, wiggle, blink, sleep, and chat bubble lines.
- Softer photo pet frame with ears, paws, shine, and expression overlay.
- Optional DeepSeek V4 Pro call through `DEEPSEEK_API_KEY`.

## What DeepSeek Does In This Version

DeepSeek is used for text intelligence:

- pet name
- personality
- cute speech lines
- petting and click reaction lines
- action ideas
- action preferences for idle behavior
- future image-generation prompt text

It does not generate the cartoon pet image in this MVP. For production, the
photo-to-cartoon step should be handled by an image generation/editing API or a
dedicated image model behind your own backend.

## Requirements

- Windows 10/11
- .NET 8 SDK with Windows Desktop workload

Check:

```powershell
dotnet --info
```

If you only see runtimes and no SDK, install the .NET 8 SDK first.

## Run

```powershell
cd .\outputs\WoXDesktopPet\src\WoXDesktopPet
dotnet run
```

## Optional DeepSeek Setup

Do not paste your API key into source code. Set it as an environment variable:

```powershell
setx DEEPSEEK_API_KEY "your_deepseek_key_here"
```

Then restart your terminal or IDE. In the app, right-click the pet and choose
`DeepSeek 生成性格`.

For production, move the DeepSeek call to a server so users never receive your
API key.

## Project Layout

```text
WoXDesktopPet/
  src/WoXDesktopPet/       WPF desktop pet app
  docs/architecture.md     product and technical roadmap
  .env.example             local env variable example
```
