#!/usr/bin/env python3
"""Verify all four shipped SKYCOLOUR values and unload restoration via live MCP."""
import json
from runtime_level_reload_interaction_test import eval_dict, restore_level

code='''var camera=get_node("/root/root/Camera")
var old_transform=camera.global_transform
var old_process=camera.is_processing()
var old_input=camera.is_processing_input()
camera.set_process(false)
camera.set_process_input(false)
var rows=[]
for item in [[0,400,400],[1,600,400],[2,600,600],[3,400,600]]:
\tcamera.global_position=Vector3(item[1],80,-item[2])
\tawait get_tree().process_frame
\tawait get_tree().process_frame
\tvar color=get_node("/root/root/WorldEnvironment").environment.background_color
\trows.append({"expected_id":item[0],"actual_id":get_node("/root/root/LevelLoader/LobbySky").get_meta("lobby_sky_island"),"rgb":[color.r,color.g,color.b]})
camera.global_transform=old_transform
camera.set_process(old_process)
camera.set_process_input(old_input)
return {"rows":rows}'''

if __name__ == '__main__':
    before=eval_dict('var e=get_node("/root/root/WorldEnvironment").environment\nreturn {"color":str(e.background_color),"mode":e.background_mode,"sky_visible":get_node("/root/root/SkyBox").visible,"level":get_node("/root/root/LevelLoader").get("CurrentLevel")}')
    # Baseline must be a park so this also tests entering and leaving lobby.
    if before['level']=='lobby':
        restore_level('jungle')
        before=eval_dict('var e=get_node("/root/root/WorldEnvironment").environment\nreturn {"color":str(e.background_color),"mode":e.background_mode,"sky_visible":get_node("/root/root/SkyBox").visible,"level":get_node("/root/root/LevelLoader").get("CurrentLevel")}')
    try:
        restore_level('lobby')
        result=eval_dict(code)
        print(json.dumps(result,indent=2))
        expected=[[243,203,191],[5,170,255],[4,44,12],[125,8,8]]
        assert len(result['rows']) == len(expected)
        for row,rgb in zip(result['rows'],expected):
            assert row['expected_id']==row['actual_id'], row
            assert all(abs(a-b/255)<0.00001 for a,b in zip(row['rgb'],rgb)), row
    finally:
        restore_level(before['level'])
    after=eval_dict('var e=get_node("/root/root/WorldEnvironment").environment\nreturn {"color":str(e.background_color),"mode":e.background_mode,"sky_visible":get_node("/root/root/SkyBox").visible,"level":get_node("/root/root/LevelLoader").get("CurrentLevel")}')
    assert before==after, (before,after)
    print('All four TXT sky colors and park environment restoration passed')
