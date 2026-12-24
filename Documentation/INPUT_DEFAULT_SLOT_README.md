# Default input slot

Input node headings use larger, bold text with higher contrast: white in the dark theme and near-black in the light theme. A full-width gray strip behind each title uses `#505050` in dark mode and `#BDBDBD` in light mode, with 8 px horizontal and 4 px vertical padding.

Newly created HDA inputs start with one empty object slot, so an object can be assigned immediately without clicking **Add Slot**.

- Applies to inputs created through the shared input-node setup, including geometry inputs and node-input parameters.
- Both object and HDA input lists start with one empty slot. Transform offsets retain their normal identity defaults, including scale `(1, 1, 1)`.
- Add Slot still adds more entries. Clear still empties a list; drawing the Inspector does not recreate a cleared slot.
- Existing saved input lists and restored presets are not migrated or overwritten. A newly dropped HDA demonstrates the new default.
- This does not change the number of multiparm entries or scalar asset-path fields.

Check in Unity: drop an HDA with several inputs; confirm one empty slot per input; assign an object; switch a fresh input to HDA mode; add/remove/clear slots; recook and save/reopen. Also restore a preset and verify its exact input count. Unity compilation and live cooking remain unverified here.


## Adding multiple objects

Lock the Inspector on the HDA when selecting several Hierarchy objects. Drag them or compatible Project prefabs onto **Drop objects here to add inputs** below the desired input. The same control appears on node-input parameters. Only the target input changes.

Each distinct GameObject in the drop fills one empty slot in order, then remaining objects get new slots. Assigned objects and existing offset settings stay in place. A later drop can add the same object again. Dragging a component uses its GameObject. The receiving HDA root and incompatible items are skipped.

- **UNITY_MESH** accepts GameObjects, including the Spline input when its type is UNITY_MESH. Geometry export still depends on the available input interfaces.
- **HDA** requires a Houdini asset root. **CURVE** requires an HDA with curves.
- **TERRAIN**, **BOUNDING_BOX**, **TILEMAP** and **SPLINE** require the corresponding Terrain, HEU_BoundingVolume, Tilemap or SplineContainer component.

With **Parameter Change** off, slots appear immediately. Press **Recook** to upload them. If changing input type manually, recook before dropping objects.

## Instance Inputs — 13 October 2026

New Instance Inputs override lists now start empty. They no longer automatically add the original source object as an override. The generated instances continue using the source specified by the HDA when no overrides are present. Add an override manually when you want to substitute another object.

The default-slot feature for Input Nodes remains unchanged: newly created input nodes still start with one slot. Existing saved instance override entries are preserved; remove unwanted entries manually or use a fresh HDA instance to check the new default.

### Verification

- Create a fresh 05_baseline_prefab, assign a valid Unity Prefab and recook. Expect three instances and an empty Instance Inputs override list.
- Recook again: the list remains empty and instances are still generated.
- Add an instance override manually and recook: the replacement is used. Remove it and recook: the original HDA source is used again.
- Check packed/object instancing with no overrides and with an explicitly added override.
- Create a fresh HDA with input nodes: one input slot is still present by default.
- Save/reopen an HDA with explicit overrides: they remain intact.

Source paths were reviewed; Unity compilation and runtime verification are still required.
