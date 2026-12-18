# R1 · An open sky around a warm island

**Pick: Kitepost.** Keep the copper-tile roof, green grass, Ground/Sun actors and honey windows as the warm subject. Surround them with powder-blue air, a quieter blue lake and pale cloud-paper controls. A single honey New World face leads the eye from the menu to the cottage. The focus bracket is blue, not honey: loading an existing save must look just as focused as starting a new one.

**What the actual menu shows.** In Sam’s supplied native 1440×900 Windows menu, four flat colors make up 57.08% of all pixels: canvas `#173830`, nav `#14382E`, lake `#47746A`, cards `#173D31`. The two actors already read against grass in the quiet area in front of the cottage; drawing attention to the silhouette does not require recoloring them. The 960×640 client shows a 960×600 viewport. No 960-wide *menu* frame was included in the selected Windows evidence; the small-size observations below are design predictions using the same composition, not native test results.

|Role (sRGB)|Kitepost · chosen|Spring glass|Apricot dawn|
|---|---|---|---|
|Sky / canvas|A8DAFA|B7E3F8|B9D7FD|
|Cloud panel / occasional paper|E7F4FB / FFF5DF|EAF8F7 / FFF5DD|F1F1FA / FFF1EA|
|Ink / secondary|20374A / 405568|234347 / 3E585C|30364D / 4A5067|
|Boundary / focus|375A73 / 154D78|365C61 / 3D436D|515A76 / 66445C|
|Primary-action face|F5C776|A6DCBD|FFC9AC|
|Disabled fill / lettering|C6DCE7 / 4B5C69|CBDFDF / 4C5F61|D9DFEA / 525C6C|

* **Kitepost.** At 1440, honey echoes the roof without consuming the view. At 960, a dark glyph keyline on the pale button face separates the leafy New World symbol from the background; a two-physical-pixel focus cue stays distinct from the mark for a selected preset.
* **Spring glass.** At 1440, mint and the warm roof make a placid garden. At 960, the mint accent competes with the green New World icon, turf and three green preset symbols. More dark outlines would recover separation, at the cost of visual noise.
* **Apricot dawn.** At 1440, a fruit-colored button and lilac shadows offer an inviting nursery look. At 960, the roof, torch and apricot action all compete for the same warm accent; the small Sun actor is less of a focal point. Contextual judgement, not a preference survey.

**Checks.** Calculated on flat sRGB roles (not sampled final glyphs), minima against sky/cloud/paper/primary-action for **ink / secondary / boundary / focus** are Kitepost **7.80 / 4.90 / 4.63 / 5.63** to one; Spring **6.92 / 4.93 / 4.75 / 6.12**; Apricot **8.07 / 5.39 / 4.62 / 5.58**. Disabled lettering on its dedicated face: **4.88 / 4.86 / 5.05**. Keep labels on opaque fills. Use at least 3 logical pixels for necessary focus/step marks: 3×(960/1440) = 2 physical pixels at the small client. Retain the dark-green boot CRT as an intentional exception.

**Evidence → inference.** [Robinson-Yu on A Short Hike](https://blog.playstation.com/2021/08/05/crafting-a-tiny-open-world-a-look-behind-the-scenes-at-the-creation-of-a-short-hike/) describes seeking readability in low-resolution 3D; apply that constraint by protecting the existing actors’ silhouettes, not by borrowing his art. [Xbox XAG 102](https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/102) distinguishes active, inactive and moving backgrounds; check the lowest-contrast meaningful area, not average color. [W3C’s non-text contrast examples](https://www.w3.org/WAI/WCAG22/Understanding/non-text-contrast) clarify which visual states and edges need contrast. These inform review; they do not prove a Godot UI accessible or these colors universally best. All swatches are original selections; no reference art/assets sampled or included.
