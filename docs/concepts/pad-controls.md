---
title: Pad Controls
summary: How the park windows are driven with a pad, and what of it this branch implements.
kind: concept
status: partial
audience: both
last_verified: 2026-12-25
source_paths:
  - scripts/Runtime/UI/Inc/Windows/IncMissionDialog.cs
  - scripts/App/GamepadControls.cs
related:
  - ../projects/godot-runtime.md
---

# Pad Controls

An OpenTPI design: the original is a mouse game. This page records the rules a window follows
with a pad, starting with the Objectives and Challenges window.

## Rules

- A window that has pad buttons of its own shows no selection cursor.
- Each button of the window carries the picture of the pad button that presses it
  (`content/input`), the same pictures everywhere.
- The shoulder buttons switch tabs, B closes, the right stick scrolls long text.
- What a button does never depends on where the pointer is.

## Objectives and Challenges

| Button | Action | In this branch |
|---|---|---|
| A | Start the mission's clearing, or accept the challenge | no: A clicks under the cursor |
| B | Close | yes, the shared window rule |
| X | Help | no |
| Y | Listen again | no |
| R3 | Details | no |
| L1 / R1 | Objectives / Challenges | yes, with their pictures |
| Up / Down | Choose a challenge, or scroll the mission text | no |
| Right stick | Scroll the text | yes |

The other windows do not follow these rules yet.

The full table was built and reported in an earlier work session (an APK was built, never
installed: the AYN Thor was not seen by adb). Those bindings are not in this branch's code; the
"In this branch" column is what the code here does.

## Not tested on hardware

The shoulder buttons and the right stick of this branch have not been tried with a real pad.

## Open point: entering a park from the personnel file

In `Game.exe`, "Enter" (`00548570`) opens a briefing window, which then activates the profile
(`00547750`). No camera movement was seen on that path. The loading itself and the resume of a
save were not decompiled, so an effect may still be there. OpenTPI's table turn and fade
(`LevelLoader.TableTravel.cs`) rest on the owner's account of the original.
