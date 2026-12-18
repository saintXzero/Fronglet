#!/usr/bin/env python3
"""Describe and verify resolved baseline/working icon inputs. No Godot or third-party modules."""
import argparse, json, re
from bake import ROOT, ART, read_masks, read_aliases
def build():
    _,tiles=read_masks(); aliases=read_aliases(tiles); known=set(tiles)|set(aliases)
    groups=[]
    def group(file,why,keys):
        keys=sorted(set(keys))
        if not keys:raise ValueError("Empty mandatory source route: "+why)
        missing=set(keys)-known
        if missing:raise ValueError(f"{file} ({why}): missing {sorted(missing)}")
        groups.append({'source':file,'route':why,'keys':keys})
    def read(path):return (ROOT/path).read_text(encoding='utf-8')
    def quoted(x):return re.findall(r'"([a-z][a-z0-9_-]*)"',x)
    p='src/Simulation/PersonalEconomy.cs';m=re.search(r'string\[\]\s+Kinds\s*=\s*\[([^\]]+)\]',read(p));group(p,'ItemCatalog.Kinds → held and workplace ItemTile.Kind',quoted(m[1]))
    p='src/Simulation/GameplaySystems.cs';text=read(p);m=re.search(r'BuildingKinds\s*=\s*\[([^\]]+)\]',text);group(p,'BuildingKinds → observer tiles; town_hall exists but is not placeable through this palette',quoted(m[1])+(['town_hall'] if '"town_hall"' in text else []))
    p='src/World/GameplayUi.cs';text=read(p)
    group(p,'Tool(glyph, caption, detail, action) → ActionTile.Glyph',re.findall(r'\bTool\(\s*"([^"]+)"',text))
    group(p,'toolbar keys and hand palette via (key, caption) → ToolbarIcon.Icon / ActionTile.Glyph',re.findall(r'\("([a-z_]+)"\s*,\s*"(?:Time ·|World ·|Hand ·|Items ·|Build ·|Carry"|Knife")',text))
    group(p,'inspector tab names; available through shared resolver',re.findall(r'\("([a-z_]+)"\s*,\s*"(?:Life|Bonds|Items|Mind|Planning|Events|Work)"',text))
    p='src/UI/SaveHub.cs';text=read(p)
    # Nav wrapper forwards parameter 2. Updated menus can use the same production
    # ids through a different wrapper; those ids are still explicit in publicAliases.
    nav=re.findall(r'\bNav\(\s*"[^"]+"\s*,\s*"([a-z_-]+)"',text)
    if nav:group(p,'Nav(caption, icon, callback) → MenuNavButton.IconKind',nav)
    p='src/UI/SettingsWindow.cs';text=read(p)
    category=re.findall(r'\(\d+,\s*"(world|graphics|audio|cube|accessibility)"\)',text)
    if category:group(p,'settings section tuples → tabs',category)
    settings=re.findall(r'ModelAction\(\s*"[^"]+"\s*,\s*"([a-z_-]+)"',text)
    if settings:group(p,'ModelAction(caption, icon, ...) → Button.Icon',settings)
    p='src/Simulation/Appraisal.cs';text=read(p);ranked=re.search(r'var ranked=.*?MaxBy',text,re.S);group(p,'dominant emotion values; available status symbols, no simulation change', re.findall(r'\("([a-z]+)",',ranked[0]))
    direct=[]
    for src in sorted((ROOT/'src').rglob('*.cs')):
        if 'obj' in src.parts or 'bin' in src.parts:continue
        rel=str(src.relative_to(ROOT));text=src.read_text(encoding='utf-8-sig')
        keys=re.findall(r'GameIcons\.(?:Get|Ui)\(\s*"([a-z0-9_-]+)"',text)
        if keys:group(rel,'literal Get/Ui call',keys)
        for expression in sorted(set(re.findall(r'GameIcons\.(?:Get|Ui)\(([^()\n]{1,80})\)',text))):
            if not expression.startswith('"'):direct.append({'source':rel,'expression':expression})
    return {'basis':'Scanned public source; explicit routes and all discovered nonliteral API expressions below. Optional symbols and aliases are not claims of gameplay, nor evidence every control uses an icon.',
            'nativeCell':16,'fallback':'missing','catalogue':list(tiles),'publicAliases':aliases,'routes':groups,'dynamicCallSites':direct}
if __name__=='__main__':
    args=argparse.ArgumentParser(description=__doc__);args.add_argument('--write',action='store_true');a=args.parse_args()
    d=build()
    if a.write:(ART/'usage.json').write_text(json.dumps(d,indent=2)+'\n')
    print(f"PIXEL_ICON_USAGE_OK {len(d['catalogue'])} symbols, {len(d['publicAliases'])} aliases, {len(d['routes'])} source routes, {len(d['dynamicCallSites'])} non-literal API expressions documented")
