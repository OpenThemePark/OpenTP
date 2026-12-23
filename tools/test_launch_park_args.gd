extends SceneTree
const Launch = preload("res://tools/launch_park.gd")
func _initialize():
    var tests := [
        [["--level","menu"],"menu",false], [[], "", false], [["--level"], "", false], [["--level", ""], "", false],
        [["--level", "Lobby"],"lobby",false], [["--level=ARABIAN","--cameraIntro=true"],"arabian",true],
        [["--level","Space","--cameraIntro","false"], "space",false], [["science","--cameraIntro","true"],"science",true],
        [["--cameraIntro","true","--level","Water"],"water",true], [["wintro"],"wIntro",false],
        [["--level","JUNGLE"],"jungle",false], [["--level","hallow"],"hallow",false], [["Fantasy"],"fantasy",false]
    ]
    for test in tests:
        var got = Launch.parse_args(PackedStringArray(test[0]))
        if got.get("park") != test[1] or got.get("intro") != test[2]:
            printerr("FAIL ", test, got)
            quit(1)
            return
    for bad in [["unknown"], ["water","junk"], ["--cameraIntro","oops"]]:
        if not Launch.parse_args(PackedStringArray(bad)).is_empty():
            quit(1)
            return
    print("16 argument tests passed")
    quit()
