# Battle art

Every model and ground picture in `game/assets/military/` is made by these scripts with Blender as a Python module (`pip install bpy`). Nothing is downloaded.

```
python3 tools/art/models.py            # everything, about a minute
python3 tools/art/models.py soldier    # one job: soldier, civilian_a, civilian_b, wisp,
                                       # carapace, skitter, weapons, scenery, surfaces
```

| File | What it holds |
| --- | --- |
| `models.py` | Figures, poses and movements, weapons, scenery, ground surfaces |
| `rig.py` | Skeleton, limb posing and baking the painted textures |
| `figures.py` | Materials and the soldier's body and kit |
| `props.py` | Trees and rocks |
| `kit.py`, `stage.py` | Shapes, materials and Blender setup |
