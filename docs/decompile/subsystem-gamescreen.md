---
title: Game Screen State Machine
summary: Hub page for Game.exe screen-state-machine, UI family, runtime, and cinematic decompilation notes.
kind: reference
status: active
audience: both
last_verified: 2026-04-26
source_paths:
  - OGData/Game.exe
related:
  - subsystem-gamescreen-ui.md
  - subsystem-gamescreen-runtime.md
  - subsystem-gamescreen-cinematics.md
  - index.md
  - subsystem-startup.md
  - entry-winmain.md
---

# Game Screen State Machine

This topic had grown too large to stay useful as a single file. It is now split into focused
reference pages:

- [Game Screen UI Families](subsystem-gamescreen-ui.md)
  UI constructors, screen-family identification, layout grammar, navigation model, and the
  per-screen reconstruction matrix.
- [Game Screen Runtime And Dispatch](subsystem-gamescreen-runtime.md)
  Dispatch table, screen registration, class hierarchy, runtime loop, UI primitive/runtime internals,
  modal helpers, options/config plumbing, and related render-path notes.
- [Game Screen Cinematics And ATM](subsystem-gamescreen-cinematics.md)
  Attract-tour mode, intro/park-theme movie playback, and their screen-state flows.

## Quick Guide

Use the UI page when you want to know:
- which original screens likely existed
- what data each screen exposed
- which original UI components belong to each screen
- what layout zones those screens likely used

Use the runtime page when you want to know:
- how screens are registered and switched
- how the gameplay loop calls into UI and render systems
- how the original widget/primitive runtime worked
- how options dialogs, tooltips, prompts, and modal shells were built

Use the cinematics page when you want to know:
- how attract mode (ATM) worked
- how intro and park-theme movies were sequenced
- which dedicated screen slots handled non-gameplay presentation flows
