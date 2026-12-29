from kit import *

def materials():
    return dict(
        camo=mat("camo", ["3d4228", "5c5f37", "6e5a39", "2b2d20"], 5.5, 0.95, 0.25, stops=[0.0, 0.44, 0.53, 0.6]),
        trousers=mat("trousers", ["4a4a2e", "5e5c3a", "3a3b27"], 6, 0.95, 0.3),
        olive=mat("olive", "4c5130", 9, 0.9, 0.3), web=mat("web", "5f5636", 14, 0.95, 0.4),
        boot=mat("boot", "231b14", 8, 0.55, 0.2), skin=mat("skin", "b98563", 12, 0.6, 0.05),
        hair=mat("hair", "2e2117", 20, 0.7), gun=mat("gun", "1d1f20", 10, 0.38, 0.0, 0.7),
        wood=mat("stockw", "4a2f1b", 9, 0.5, 0.1), glove=mat("glove", "2c2a22", 9, 0.8, 0.2),
        beret=mat("beret", "2f4a2c", 30, 0.9, 0.3), lens=mat("lens", "3a5f6f", 3, 0.08, 0.0, 0.8),
        strap=mat("strap", "3c3a25", 14, 0.9))
