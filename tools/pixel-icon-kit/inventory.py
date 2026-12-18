#!/usr/bin/env python3
"""Describe and verify source-derived icon inputs. No Godot or third-party modules."""
import argparse, json, re
from pathlib import Path
from bake import ROOT, ART, read_masks, read_aliases
def build(source_root=ROOT):
    _,tiles=read_masks(); aliases=read_aliases(tiles); known=set(tiles)|set(aliases)
    groups=[]
    def group(file,why,keys):
        keys=sorted(set(keys))
        if not keys:raise ValueError("Empty mandatory source route: "+why)
        missing=set(keys)-known
        if missing:raise ValueError(f"{file} ({why}): missing {sorted(missing)}")
        groups.append({'source':file,'route':why,'keys':keys})
    def read(path):return (source_root/path).read_text(encoding='utf-8-sig')
    def quoted(x):return re.findall(r'"([a-z][a-z0-9_-]*)"',x)
    p='src/Simulation/PersonalEconomy.cs';m=re.search(r'string\[\]\s+Kinds\s*=\s*\[([^\]]+)\]',read(p));group(p,'ItemCatalog.Kinds → held and workplace ItemTile.Kind',quoted(m[1]))
    p='src/Simulation/GameplaySystems.cs';text=read(p);m=re.search(r'BuildingKinds\s*=\s*\[([^\]]+)\]',text);group(p,'BuildingKinds → observer tiles; town_hall exists but is not placeable through this palette',quoted(m[1])+(['town_hall'] if '"town_hall"' in text else []))
    m=re.search(r'FoodTypes\s*=\s*\[([^\]]+)\]',text);group(p,'FoodTypes → observer food-offering ItemTile.Kind',quoted(m[1]))
    p='src/World/GameplayUi.cs';text=read(p)
    group(p,'Tool(glyph, caption, detail, action) → ActionTile.Glyph',re.findall(r'\bTool\(\s*"([^"]+)"',text))
    group(p,'toolbar keys and hand palette via (key, caption) → ToolbarIcon.Icon / ActionTile.Glyph',re.findall(r'\("([a-z_]+)"\s*,\s*"(?:Time ·|World ·|Hand ·|Items ·|Build ·|Carry"|Knife")',text))
    group(p,'inspector tab names; available through shared resolver',re.findall(r'\("([a-z_]+)"\s*,\s*"(?:Life|Bonds|Items|Mind|Planning|Events|Work)"',text))
    offerings=re.findall(r'_basketCategory\s+switch\s*\{([^}]+)}',text,re.S)
    if offerings:group(p,'Observer tool/resource offerings → ItemTile.Kind',[key for entry in re.findall(r'=>\s*\[([^\]]+)\]',offerings[0]) for key in quoted(entry)])
    p='src/World/EggCareUi.cs';text=read(p)
    if 'GameIcons.Get(kind)' in text:group(p,'Egg care tuple → Button.Icon',re.findall(r'\("([a-z0-9_-]+)"\s*,\s*"(?:Offer food|Clean gently|Play a little|Keep warm)"\)',text))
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
    for src in sorted((source_root/'src').rglob('*.cs')):
        relative=src.relative_to(source_root)
        if 'obj' in relative.parts or 'bin' in relative.parts:continue
        rel=relative.as_posix();text=read(relative)
        api=r'\bGameIcons\.(?:Get|Ui)\(\s*'
        keys=re.findall(api+r'"([^"\r\n]+)"',text)
        if keys:group(rel,'literal Get/Ui call',keys)
        switch=re.findall(api+r'[^(){}]+?\bswitch\s*\{([^{}]*)}\s*\)',text)
        if switch:group(rel,'Get/Ui switch branch → live control icon',[key for body in switch for key in quoted(body)])
        headings=re.findall(r'\bPixelForms\.Heading\(\s*[^,\r\n]+,\s*"([^"\r\n]+)"\s*\)',text)
        if headings:group(rel,'PixelForms.Heading(title, icon) → TextureRect.Texture',headings)
        for expression in sorted({' '.join(e.split()) for e in re.findall(api+r'([^()]+?)\s*\)',text)}):
            if not expression.startswith('"'):direct.append({'source':rel,'expression':expression})
    return {'basis':'Scanned project source; explicit routes and detected nonliteral API expressions below. Optional symbols and aliases are not claims of gameplay, nor evidence every control uses an icon.',
            'nativeCell':16,'fallback':'missing','catalogue':list(tiles),'publicAliases':aliases,'routes':groups,'dynamicCallSites':direct}
if __name__=='__main__':
    args=argparse.ArgumentParser(description=__doc__)
    mode=args.add_mutually_exclusive_group()
    mode.add_argument('--write',action='store_true',help='refresh the usage manifest alongside the editable art')
    mode.add_argument('--check',action='store_true',help='fail if the tracked usage manifest differs from the source scan')
    args.add_argument('--source-root',type=Path,default=ROOT,help='scan a read-only assembled source tree; use the local icon data')
    a=args.parse_args();d=build(a.source_root.resolve())
    manifest=ART/'usage.json';data=json.dumps(d,indent=2)+'\n'
    if a.write:manifest.write_text(data,encoding='utf-8',newline='\n')
    if a.check and data!=manifest.read_text(encoding='utf-8'):raise SystemExit('Icon usage manifest is stale; run inventory.py --write against the assembled source.')
    print(f"PIXEL_ICON_USAGE_OK {len(d['catalogue'])} symbols, {len(d['publicAliases'])} aliases, {len(d['routes'])} source routes, {len(d['dynamicCallSites'])} non-literal API expressions documented")
