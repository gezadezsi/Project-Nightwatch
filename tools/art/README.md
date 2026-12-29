# Model generator for the military art test

The models in `game/assets/military/` are drawn by these scripts. They need Blender as a Python module (`pip install bpy`, version 5.3.1).

    python3 tools/art/rig.py          # soldier.glb, rigged and animated
    python3 tools/art/export_map.py   # map.glb and alien.glb
