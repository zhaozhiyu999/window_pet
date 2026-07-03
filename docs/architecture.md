# Architecture

## Goal

The product should feel like a real desktop companion while keeping memory and
CPU usage low. The runtime should avoid shipping large AI models in the Windows
client.

## MVP Runtime

```text
WPF desktop client
  -> transparent always-on-top pet window
  -> local photo import
  -> local animation state machine
  -> optional DeepSeek text planner
  -> local asset and settings cache
```

The pet window is intentionally simple. It uses WPF drawing, image brushes, and
timed animations instead of a game engine or Electron shell.

## Production Runtime

```text
Windows desktop client
  -> upload pet photo to your backend
  -> backend calls image generation/editing provider
  -> backend calls DeepSeek for personality/action prompts if useful
  -> backend returns transparent PNG/WebP sprite sheets
  -> client caches and plays assets locally
```

The user-facing app should not contain provider API keys. Keys belong on the
backend.

## Why Not Local AI In The Client

Local image generation would increase installer size, memory use, GPU
requirements, and support complexity. A desktop pet should spend almost all of
its lifetime playing cached lightweight assets.

## Next Milestones

1. Replace the circular photo display with generated transparent cartoon PNGs.
2. Add sprite-sheet playback for idle, happy, sleep, drag, and tap actions.
3. Add a small asset-generation backend.
4. Add account/credit limits before public release.
5. Add full-screen detection and auto-idle for games/videos.

