#!/usr/bin/env python3
"""Live Godot regression: lobby choice and archive rendering. Requires MCP :9090.
Run --choices for the UI contract, or without arguments for load/reload coverage.
Restores the original level; does not change original assets.
"""
import json
import sys
from runtime_level_reload_interaction_test import rpc, eval_dict, restore_level, LOADER

CHOICES = '''var choices=[]
for n in get_tree().root.find_children("*", "Button", true, false):
    if n.get_parent() is GridContainer and n.text in ["science","water","arabian","jungle","hallow","fantasy","space","wIntro","demo","lobby"]:
        choices.append(n.text)
return {"choices":choices}'''
PROBE = '''var loader=get_node("/root/root/LevelLoader")
var models=[]
var surfaces=0
var textured=0
for n in loader.find_children("*", "MeshInstance3D", true, false):
    if n.has_meta("dbg_model"):
        models.append(str(n.get_meta("dbg_model")))
        for i in range(n.mesh.get_surface_count()):
            surfaces+=1
            var mat=n.get_active_material(i)
            if mat is ShaderMaterial and mat.get_shader_parameter("Color") is Texture2D:
                textured+=1
            elif mat is BaseMaterial3D and mat.albedo_texture!=null:
                textured+=1
return {"level":loader.get("CurrentLevel"),"models":models,"surfaces":surfaces,"textured":textured,"floor":loader.get_node_or_null("floor")!=null,"origin_in_view":get_node("/root/root/Camera").is_position_in_frustum(Vector3(400,0,-400))}'''

def check_render():
    result=eval_dict(PROBE.replace("    ", "\t"))
    print(json.dumps(result, indent=2))
    assert result["level"] == "lobby", result
    models=[name.lower() for name in result["models"]]
    assert "base.md2" in models, "lobby.wad/terrain/Base.MD2 missing"
    assert "fan_gate.md2" in models, "lobby gate geometry missing"
    assert result["textured"] == result["surfaces"] > 0, "lobby textures not fully bound"
    assert len(result["models"]) == 9, "TXT-selected lobby geometry missing or duplicated"
    assert not result["floor"], "lobby must not invent a park tile floor"
    assert result["origin_in_view"], "lobby models remain outside the previous park camera view"
    return result

def check_layout():
    result=eval_dict('''var result={}
for name in ["jungle","fantasy","hallow","space"]:
\tvar n=get_node("/root/root/LevelLoader").get_node_or_null("terrain/"+name)
\tif n!=null: result[name]={"position":[n.position.x,n.position.y,n.position.z],"yaw":n.rotation_degrees.y,"models":n.get_child_count()}
var env=get_node("/root/root/WorldEnvironment").environment
return {"islands":result,"sky":[env.background_color.r,env.background_color.g,env.background_color.b]}''')
    print(json.dumps(result, indent=2))
    expected={"jungle":([400,0,-400],-90),"fantasy":([600,0,-400],-270),"hallow":([600,0,-600],-180),"space":([400,0,-600],0)}
    assert set(result["islands"])==set(expected), "TXT-defined island roots missing"
    for name,(position,yaw) in expected.items():
        actual=result["islands"][name]
        assert actual["position"]==position, (name,actual)
        assert abs(((actual["yaw"]-yaw+180)%360)-180)<0.001, (name,actual)
        assert actual["models"]==2, (name,actual)
    assert all(abs(a-b/255)<0.00001 for a,b in zip(result["sky"],[243,203,191])), "jungle SKYCOLOUR not applied"


def main():
    if "--layout" in sys.argv:
        check_layout()
        return
    if "--choices" in sys.argv:
        result=eval_dict(CHOICES.replace("    ", "\t"))
        print(json.dumps(result))
        assert "lobby" in result["choices"], "debug selector lacks lobby"
        assert "demo" not in result["choices"], "obsolete demo remains"
        return
    rpc("mouse_move", {"x":960,"y":540})
    original=rpc("get_property", {"node_path":LOADER,"property":"CurrentLevel"})["value"]
    if "--ui" in sys.argv:
        button_code='''for n in get_tree().root.find_children("*", "Button", true, false):
\tif n.text=="lobby":
\t\treturn {"visible":n.is_visible_in_tree(),"x":n.get_global_rect().get_center().x,"y":n.get_global_rect().get_center().y}
return {"error":"lobby button missing"}'''
        button=eval_dict(button_code)
        if not button["visible"]:
            rpc("key_press", {"key":"F1"})
            button=eval_dict(button_code)
        assert button["visible"]
        rpc("click", {"x":button["x"], "y":button["y"]})
        rpc("mouse_move", {"x":960,"y":540})
        eval_dict('await get_tree().create_timer(0.5).timeout\nreturn {}')
        check_render()
        labels=eval_dict('var labels=[]\nfor n in get_tree().root.find_children("*", "RichTextLabel", true, false):\n\tif n.is_visible_in_tree(): labels.append(n.text)\nreturn {"labels":labels}')
        assert "(no level SAM loaded)" in labels["labels"], "lobby incorrectly presents a park SAM"
        print("Actual lobby button click passed; lobby left visible")
        return
    try:
        eval_dict('get_node("/root/root/LevelLoader").call("Reload", "lobby")\nawait get_tree().create_timer(0.5).timeout\nreturn {}')
        first=check_render()
        eval_dict('get_node("/root/root/LevelLoader").call("Reload", "lobby")\nawait get_tree().create_timer(0.5).timeout\nreturn {}')
        second=check_render()
        assert first==second, "repeated lobby load accumulated or lost geometry"
    finally:
        restore_level(original)

if __name__ == "__main__":
    main()
