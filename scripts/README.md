# Scripts

The Godot runtime is organized by subsystem:

- `App/` for scene bootstrapping and one-shot startup flow.
- `Runtime/Loading/` for `LevelLoader` and asset discovery/binding helpers.
- `Runtime/Rendering/` for camera, skybox, sign, and rendering-adjacent nodes.
- `Runtime/Animation/` for animation playback helpers.
- `Runtime/UI/` for runtime HUD and debug UI.
- `Runtime/Data/` for runtime-facing data loaders and models.
- `Runtime/VM/` for runtime ride-script integration.

See [docs/projects/godot-runtime.md](../docs/projects/godot-runtime.md) and [docs/concepts/rendering-order.md](../docs/concepts/rendering-order.md).
