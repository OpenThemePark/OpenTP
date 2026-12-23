# Godot .NET --headless --script res://tools/export_texture_pack.gd -- [pack folder to convert]
# Writes every original picture to extracted/texture-pack-originals with index.html.
# With a folder name under mods/, its path overrides are also converted to flat names.
extends SceneTree

func _initialize():
    var data = OS.get_environment("OPENTPI_DATA")
    if data == "":
        data = ProjectSettings.globalize_path("res://OGData/Data")
    var args = OS.get_cmdline_user_args()
    var exporter = load("res://scripts/Runtime/Rendering/TexturePackExporter.cs").new()
    print(exporter.Export(data, ProjectSettings.globalize_path("res://extracted/texture-pack-originals"),
        args[0] if args.size() > 0 else ""))
    quit()
