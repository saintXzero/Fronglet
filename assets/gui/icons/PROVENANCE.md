# Field Notes • Fronglet pixel glyphs

Original first-party work for this Fronglet GUI candidate. No downloaded icons, font glyphs, screenshots, model-generated bitmap art, third-party packs, or modifications of the old atlas/SVGs. No third-party artwork license or attribution to carry forward. This handback does not publish the art or grant a new license over the game.

Edit `field-notes.pixels`: one section per icon, exactly sixteen 16-character rows. A dot means transparent; every colored character references the palette above the first section. Outlines, highlights and every occupied position are editable. New real item/building IDs must come from the game, not this catalogue. Add a public synonym on a tab-separated line in `aliases.tsv` rather than duplicating a cell.

Run `python -B tools/pixel-icon-kit/bake.py` from the checkout to regenerate the plain RGBA PNG sheet and managed atlas. The PNG is an actual-size visual reference, not a game dependency. Runtime uses baked pixel indices, an in-memory RGBA8 texture without mipmaps, and one cached region per canonical glyph. It never imports, opens, decodes or rasterizes a menu image from disk. Unknown IDs share one broken-corner purple question badge.
