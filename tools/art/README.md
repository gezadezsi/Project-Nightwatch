# Art

Every model and ground picture in `game/assets/military/`, and every menu picture in `game/assets/ui/`, is made by these scripts with Blender as a Python module (`pip install bpy`). Nothing is downloaded.

```
python3 tools/art/models.py            # everything, about a minute
python3 tools/art/models.py soldier    # one job: soldier, civilian_a, civilian_b, wisp,
                                       # carapace, skitter, weapons, scenery, surfaces
python3 tools/art/pictures.py          # menu pictures, after models.py, a few minutes
python3 tools/art/pictures.py icons    # one job: icons, portraits, facilities, craft, skin
```

| File | What it holds |
| --- | --- |
| `models.py` | Figures, poses and movements, weapons, scenery, ground surfaces |
| `pictures.py` | Item icons, portraits, base buildings, aircraft, panels and buttons |
| `rig.py` | Skeleton, limb posing and baking the painted textures |
| `figures.py` | Materials and the soldier's body and kit |
| `armour.py` | The three armour suits |
| `props.py` | Trees and rocks |
| `kit.py`, `stage.py` | Shapes, materials and Blender setup |

`python3 tools/art/backdrop.py` paints the picture behind the menus (`game/assets/ui/title.jpg`).
