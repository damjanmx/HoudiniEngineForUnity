# Houdini Engine for Unity — Custom Hierarchy Extensions

## Changelog and usage documentation

**Updated:** 30 December 2026 · **Base:** Houdini Engine for Unity 22.0.508  
**Status:** Source merge checked. Unity compilation and Houdini cooking pending. Earlier entries and feature guides describe the builds on which changes were introduced.

Stage numbers below describe this project's changes; they are not official SideFX release numbers.

**Compatibility notice:** The current patch is **not strictly opt-in**. Some instance-property, cleanup, grouping, baking, and material-reset changes run even when none of the four custom attributes exist. A change that restores the original code paths whenever custom attributes are absent has been discussed but **has not been implemented**.

---

## Unity project paths

**30 December 2026.** Restart an existing Houdini Engine session after updating the plugin. During session initialization the Unity Editor sets two variables on the Houdini server, replacing any previous values of the same names. Use a separate session for each project.

| Variable | Example |
| --- | --- |
| `$UNITY_PROJECT` | `D:/Golf Course` |
| `$UNITY_ASSETS` | `D:/Golf Course/Assets` |

For **Land Splat**, add a String parameter named `land_splat` with the tag `heuassetpath` set to `1`. Drag an image from the Unity Project window onto it. For a value like `Assets/Textures/land_splat.png`, use this in a File node directly inside the HDA:

~~~hscript
$UNITY_PROJECT/`chs("../land_splat")`
~~~

Adjust the relative channel reference for nested nodes. For a fixed path, use `$UNITY_ASSETS/Textures/land_splat.png`. Both examples point to the same source file. Use forward slashes. The stored parameter remains relative.

The Houdini process needs access to the same filesystem paths. In standalone Houdini, define the variables yourself when testing outside a Unity session.

## Multiparm editing after a cook error

If Houdini applies a list resize but a SOP then fails, the plugin reads back the revised parameter layout when available. The Inspector keeps the selected tab and shows the applied rows so you can correct the problem and recook. Check the Console for the original error. Existing output remains from the last successful cook.

## File and folder parameters

**29 December 2026 · Unity Editor.** The `...` button opens the native picker after the Inspector finishes drawing to avoid layout errors on first selection. A changed path uses the normal parameter cook trigger. With **Parameter Change** off, press **Recook** to upload it.

## Prefab bounds

**29 December 2026 · Unity Editor.** Get dimensions from prefab references without sending mesh geometry. This is optional. Existing HDAs without the parameter need no changes.

1. On the HDA itself, add one **Operator Path** parameter named `unity_prefab_metadata`. Set the operator filter to SOP, leave the default empty and mark it **Invisible**. Keep it outside multiparms.
2. Use regular string parameters tagged `heuassetpath` (including inside multiparms) to select prefab assets. Paths generated only in VEX are not available to Unity before the cook.
3. Inside the HDA, create an Object Merge SOP directly below the HDA. Set Object 1 to the expression `` `chs("../unity_prefab_metadata")` `` and Transform to **None**. This reads just the metadata points. Allow an empty input during initial creation and when working outside Unity.
4. Connect the spline points to input 0 of a Point Wrangle and the metadata to input 1. Set `s@unity_instance` on the spline points first. Keep the metadata branch out of the final output.

On Rebuild the first cook sees HDA defaults. If no valid prefabs are available, the plugin disconnects the optional metadata parameter instead of committing an empty mesh. It refreshes the lookup after preset restoration. A failed metadata upload warns and lets the HDA attempt its cook without bounds. Keep the metadata branch tolerant of an empty path.

Each distinct valid asset path produces one point at the origin. Match by `s@unity_prefab_path`, not point number. Empty slots, invalid references and assets with no supported mesh bounds produce no point. Recook after editing a source prefab. With Parameter Change off, press **Recook** after changing selections.

| Point attribute | Meaning |
| --- | --- |
| `v@unity_bbox_min` | Minimum corner in Houdini coordinates, relative to the root pivot |
| `v@unity_bbox_max` | Maximum corner in the same space |
| `v@unity_prefab_scale` | Signed Unity root local scale, separate from the bounds |

Bounds include child transforms, all LODs, inactive and disabled mesh renderers, and skinned renderer local bounds. They exclude the root transform, colliders and particle effects. Transformed mesh boxes can overestimate rotated geometry. X coordinates are reflected and reordered for Houdini; scale is not reflected.

**Uniform fit using local X** (assumes local X is aligned to the segment, with no extra scale offsets):

```c
int pt = findattribval(1, "point", "unity_prefab_path", s@unity_instance);
if (pt >= 0)
{
    vector lo = point(1, "unity_bbox_min", pt);
    vector hi = point(1, "unity_bbox_max", pt);
    vector sc = point(1, "unity_prefab_scale", pt);
    float width = (hi.x - lo.x) * abs(sc.x);
    if (width > 1e-6)
    {
        v@scale = {1, 1, 1};
        f@pscale = chf("spacing") / width;
    }
}
```

Create the spacing parameter and link it to your desired length. The plugin multiplies the prefab's existing scale by the instance scale. For width 2, root X scale 1.5 and spacing 6, pscale is 2. Position and orientation remain up to the spline network.

## 1. Cumulative changelog

### Ramp 01 — Inspector change checks and layout

The color ramp updates from the gradient editor only on a reported change. Both ramp types close their layout rows before leaving the + and x handlers.

### Ramp 02 — Empty and single-point ramps

Houdini rejects deletion of the last ramp point. The final x is disabled, deleting the entire float curve restores its preview, and queued removals stop at one. Add First Point is a recovery control for an already empty ramp. With one point, + copies its value or color halfway toward the farther endpoint. The gradient editor appears once there are two color points.

### Ramp 03 — Ramp layout validation

Validate point counts, child references, row numbering, field types and scalar arrays before constructing the preview and UI. An incomplete ramp displays a warning instead of exposing partial controls. The check does not compare Unity graph key counts to Houdini row counts.

### Ramp 04 — Graph synchronization

Float and color graph edits use the complete set of keys. When the count changes, the plugin adjusts the end of the list and writes the edited rows using refreshed Houdini parameter offsets. A moved key no longer determines how many points are deleted. If Unity cannot display all stored positions, edit the numeric rows and recook. The + button skips an occupied midpoint.

### Ramp 05 — HAPI write validation and recovery

The + button queues the new row and its values together. Structural edits validate the live ramp and point range before resizing, then resolve fresh offsets before writing values. Normal uploads check cached ramp offsets against node storage bounds. A failed edit stops dependent writes to that ramp and reports the failed operation and point when known.

Recovery is best effort: the plugin reverses completed structural changes and restores saved values after a failed graph resize where possible. Houdini may also reject recovery. The next successful cook rebuilds the Inspector from Houdini. Check the Console and the resulting rows before retrying.

### Ramp 09 — Cache uploaded colors after successful writes

Color uploads copy the new RGB or RGBA channels into the parameter cache, including color ramp values.

### Ramp 05B — Isolate invalid ramp rows during comparison and upload

With stable storage sizes an invalid ramp is skipped by parent ID, leaving other parameters editable. If native storage sizes change, cached offsets are unsafe and the upload waits for regeneration.

### Ramp 07A — Keep ramp dropdowns and graph interpolation in sync

Ramp menus read the current point value. A graph edit updates the corresponding menu and a menu edit refreshes the preview even before cooking.

### Ramp 07B — Match each moved ramp key to at most one original row

Stationary positions are reserved first. Remaining points match by float value or RGB and proximity. With equal point counts, remaining moves use proximity. Simultaneous ambiguous edits are best effort; use the dropdowns to verify Houdini-only modes.

### Ramp 08 — Inherit interpolation on single-point insertion

Both + buttons and a single added graph key use the previous mode in position order, or the earliest mode before the first key. A graph paste preserving all positions plus one new key is indistinguishable from insertion. Multiple new keys retain graph defaults.

### Manual Recook — pending graph edits

With auto-cook off, keep editing the curve or gradient after adding or removing keys. Only the resized ramp’s numeric rows wait for Recook. Each popup update replaces that ramp’s pending graph. Returning to the original count cancels the resize and applies the final values to existing rows. Recook uploads changed fields before the layout changes, then applies the pending graphs. Numeric +/x and ordinary multiparm layout changes still use the original Inspector lock.

### Ramp editor focus

Session Sync repaints existing Scene views without requesting focus. Inspector and scene-curve editor initialization no longer activate a Scene view. Click the Scene view before using scene-curve keyboard shortcuts. No change to cook timing.

### Instance cleanup on recook

Point instances are removed using their recorded GameObjects instead of matching an `_Instance` suffix. Cleanup keeps source prefabs and instance input overrides. Generated split groups are tracked like `unity_instance_parent` groups, so adding an unrelated sibling no longer changes where split instances go. Manual objects outside generated groups are not selected for instance cleanup by name. Generated groups and their contents are replaced on recook.

Previously orphaned copies and legacy split containers may require one Rebuild. Unity verification pending.

### Instance Inputs — 22 December 2026

**INSTANCE INPUTS** starts collapsed on new HDAs. Existing HDAs keep their saved foldout state.

### Input Node multi-drop — 24 December 2026

Drop multiple GameObjects onto a regular Input Node or node-input parameter. Each compatible object fills an empty slot or gets a new one. The batch follows the existing automatic or manual cook setting. See [input usage](INPUT_DEFAULT_SLOT_README.md).

### Input node headings — 15 December 2026

Made input titles bold, increased their size by two points and adjusted their color for both Unity themes. A full-width gray strip behind each title uses `#505050` in dark mode and `#BDBDBD` in light mode, with 8 px horizontal and 4 px vertical padding.

### Multiparm edits with Parameter Change off — 22 December 2026

- Keep cooked rows and unrelated parameters visible during list edits. Review pending filenames, append another batch or cancel the pending layout change per list.
- Upload edited values before applying list or graph resizes, and close row layout groups on + and x.

### Multiparm Clear — 15 December 2026

Clear and setting the count to zero now remove rows from last to first using the HDA’s starting index. This fixes zero-based lists that could retain prefab entries.

### 22.0.508 merge — 15 December 2026

Integrated 508 asset ID handling, asset folder lookup, material key and string parameter checks. Reconciled shared hierarchy and input support with component profiles, instance overrides, duplication and baking. See [merge decisions](MERGE_508.md).

### Empty bake targets on duplication — 16 October 2026

New duplicates start with an empty **Drag & drop GameObjects / Prefabs** list. All copied bake option values remain intact. The original HDA's target list is untouched; a successful new prefab bake from the duplicate populates its own list normally. This supersedes the initial duplication patch's target-list copying. Existing duplicates are not cleared retroactively.

Source and package checks passed; Unity verification pending.


### Consistent duplicate names — 16 October 2026

New duplicates use their own generated Houdini asset name for the scene root instead of the original name plus `_copy`. For example, a duplicate named `golf_course_zone_1_7` bakes as `golf_course_zone_1_7_gravity_prefab` when the custom asset-name suffix is `_gravity` and Add _prefab Suffix is enabled. The generated number is assigned by Houdini, not forced to the next integer by this patch.

This affects new duplicates only. Existing scene objects and prefab files are not renamed. Parameter/input copying and bake naming rules are unchanged. Source checks completed; Unity verification pending.


### Duplicate input-order fix — 16 October 2026

The previous duplication patch cooked the HDA to restore its parameter layout before assigning the duplicate's inputs. That could stop duplication with `Duplicate: unable to restore parameter layout`, followed by `Duplicate is incomplete`.

The layout is now restored directly from the parameter preset, with refreshed node information and parameter input controls. Input assignments are copied before the next geometry cook. Preset application and parameter generation are checked separately; real cook failures still stop the operation.

This correction awaits Unity/Houdini testing. It does not change bake behavior or remove genuine error checks.


### Duplicate HDA state — 15 October 2026

- Refresh current parameters; restore multiparm layout before copying named parameter inputs.
- Recreate input connections and force uploads; copy input interface settings and offsets independently.
- Preserve instance overrides, omitted generation/curve/bake settings and the bake target list.
- Reuse the selected HDA subasset, scene and parent; copy root flags and additional root components.
- Retain existing curve, editable attribute, terrain, material and output component copying.
- See [DUPLICATE_HDA_README.md](DUPLICATE_HDA_README.md) for usage, shared references and limitations. Unity testing pending.


### Player-build namespace fix — 14 October 2026

- Qualified System.StringSplitOptions in HEU_HoudiniAsset so non-editor compilation does not depend on an editor-only System import.
- Includes the preceding unused Codice import removal.
- Naming logic is unchanged. Repeat the player build to verify.

### Player-build import fix — 14 October 2026

- Removed an unused Codice namespace import from HEU_AssetDatabase.cs that caused CS0246 during builds.
- No runtime or bake behavior changed; no additional package is required.

### Profile component auto-selection — 14 October 2026

- Assigning a template prefab selects all supported root components automatically.
- Manual deselections persist; protected components remain excluded.
- Template changes continue to clear old bindings. Existing profiles are not modified until their template changes.
- See [COMPONENT_PROFILES_README.md](COMPONENT_PROFILES_README.md).

### Add baked prefab to scene — 13 October 2026

- Added Add Prefab To Scene, default on, below Add _prefab Suffix.
- Bake Prefab places a connected instance in the HDA scene and deactivates the HDA only after successful placement.
- Retains baked world placement, supports scene Undo, and leaves updates/API bakes unchanged.
- See [BAKE_UPDATE_README.md](BAKE_UPDATE_README.md). Unity validation pending.

### Asset naming attribute rename — 13 October 2026

- Renamed the newly introduced naming attribute to `unity_asset_name_suffix`, matching the existing lowercase underscore naming style.
- The previous attribute name is no longer read; update any newly authored HDAs to the new name.
- Behavior is unchanged: new prefab names use asset name + attribute value + optional `_prefab`. Existing prefab update destinations remain unchanged.


### Custom prefab asset name suffix — 13 October 2026

- Added scalar detail string `unity_asset_name_suffix` for new prefab filenames and roots.
- Naming order: asset name + literal infix + optional `_prefab`.
- Preserved missing/empty behavior and existing update destinations.
- See [UNITY_ASSET_NAME_SUFFIX_README.md](UNITY_ASSET_NAME_SUFFIX_README.md). Unity test pending.

### Component profile settings copy — 13 October 2026

- Fixed initial serialized-property iteration so template settings can be copied after adding components.
- Preserved top-level copying, nested reference remapping and attribute-binding order.
- See [COMPONENT_PROFILES_README.md](COMPONENT_PROFILES_README.md) for the test 20 regression procedure. Unity retest pending.

### Instance override defaults — 13 October 2026

- New Instance Inputs override lists start empty instead of automatically adding the source object.
- Input Nodes retain their default single slot. Existing saved overrides are preserved.
- See [INPUT_DEFAULT_SLOT_README.md](INPUT_DEFAULT_SLOT_README.md).

### Bake workflow, prefab naming and update refresh — 13 October 2026

- Removed automatically added `_bakedClone` from prefab output GameObject names while preserving source names and mesh `(Clone)` names.
- Updated Project-prefab saving to save resources first and save the rebuilt hierarchy at its existing destination.
- Added synchronous prefab reimport and reload after saving. The earlier save-order patch alone did not fix missing references; manual reimport did.
- Expanded Bake by default, including a one-time expansion for existing HDAs.
- Added successful new prefab bakes to the update target list without clearing existing targets or duplicating the same reference.
- Added **Add _prefab Suffix**, default on, under Bake Options for new prefab filenames and root names.
- Existing prefab updates retain their filenames; standalone update matching remains unchanged.
- See [BAKE_UPDATE_README.md](BAKE_UPDATE_README.md), [PROJECT_PREFAB_UPDATE_FIX.md](PROJECT_PREFAB_UPDATE_FIX.md), and [TESTING.md](TESTING.md).

### Official 22.0.466 merge — October 2026

- Merged the official 22.0.466 baseline into the custom plugin, preserving custom features and existing metadata.
- Earlier changelog entries retain their original version numbers as historical context.


### Component profile property bindings — 7 October 2026

- Added component/property pickers and required `unity_cp_` attribute names.
- Added scoped numeric, boolean, string, enum, vector, color, quaternion, bounds/rect, asset-reference and fixed-tuple list conversions.
- Applied bindings after profile settings during cooking and baking, including detail-only root bindings.
- Added per-binding validation and warnings; unsupported or missing values do not block other bindings.
- See [COMPONENT_PROFILE_BINDINGS_README.md](COMPONENT_PROFILE_BINDINGS_README.md).


### Component profiles — 7 October 2026

- Added a Component Profile asset and Inspector with template selection, component checkboxes and existing-component policy.
- Added `unity_component_profile` on generated outputs/instances and detail `unity_component_profile_root` on baked prefab roots.
- Added serialized settings copying, component-reference remapping, template validation and generated-geometry protection.
- See [COMPONENT_PROFILES_README.md](COMPONENT_PROFILES_README.md) for supported components, attribute precedence and additive recook behavior.


### Baked prefab root attributes — 7 October 2026

- Added detail strings `unity_layer_root` (root and all descendants) and `unity_script_root` (root only).
- Applied both before saving new or updated prefabs, using existing layer and script utilities.
- Added detail/type validation and warnings for conflicting output values or unknown layers.
- See [PREFAB_ROOT_ATTRIBUTES_README.md](PREFAB_ROOT_ATTRIBUTES_README.md).


### Scene-folder prefab baking — 7 October 2026

- Added **Bake To The Scene Folder**, default off, in a separate **Bake Options** section below **Bake Update**.
- New prefab bakes can save their prefab and usual resource folders under the active scene directory's `HdaBakedData` folder.
- Existing prefab updates stay at their target location; explicit API destinations retain precedence.
- Renamed **Delete all baked data** to **Delete All Baked Folders**, retaining its serialized value and behavior.
- See [BAKE_UPDATE_README.md](BAKE_UPDATE_README.md) for usage and scope.


### Multiparm asset drops — 6 October 2026

- Added an independent asset drop area to supported non-ramp multiparms.
- Appends one entry per distinct dropped asset path, assigning the single `heuassetpath` string field and retaining defaults for the other new fields.
- Supports empty lists through template validation; failed batches attempt to roll back only their own entries.
- Uses the existing automatic/manual cooking workflow.
- See [MULTIPARM_ASSET_DROP_README.md](MULTIPARM_ASSET_DROP_README.md) for usage, scope and verification status.

### Latest updates — 2 October 2026

- Renamed the instance parent attribute to `unity_instance_parent`, with no alias for the previous name.
- Preserved source tag, layer and individual static flags when `unity_use_instance_flags = 1`, including descendants and bake copies.
- Set new-instance defaults to Generate Tangents off, Generate Mesh Using Points on, and spline Sampling Resolution 12. Existing serialized values remain unchanged.
- Rebased custom features on official 22.0.459. The public assembly-enumeration API fix is maintained in the preceding baseline commit.
- Collected custom documentation under the repository's `Documentation` folder; optional validation files are omitted.


### Stage 1 — Custom prefab-instance parents

Added the string point attribute `unity_instance_parent` for instances created using `unity_instance`.

- A value such as `parent_A` creates/reuses an empty parent GameObject.
- A value such as `parent_A/parent_B` creates/reuses both hierarchy levels.
- Matching paths share parents within one generated instancer output.
- Empty values leave the instance directly under the output object.
- Parent transforms are created with zero position, identity rotation, and unit scale.
- Generated parent ownership is recorded for cleanup after recooking and editor reloads.
- The bake traversal was extended to handle nested generated parents and prefab instances.
- A valid `unity_instance_parent` attribute takes precedence over `unity_split_attr`.

### Stage 2 — Instance names and suffixes

Added two string point attributes for `unity_instance` prefabs:

| Attribute | Behavior |
|---|---|
| `unity_instance_name` | Replaces the generated instance root's name. |
| `unity_instance_suffix` | Appends text to the source prefab name, or to the custom name when both attributes are set. |

Names and suffixes are used literally. No separator or uniqueness counter is automatically appended. When both values are absent or empty, the existing naming function is used, including applicable `instance_prefix` behavior. Prefab assets and their child names are not renamed by these attributes.

### Stage 3 — Mesh names and hierarchy paths

Added the string primitive attribute `unity_path` for normal HDA mesh generation.

- Primitives with the same normalized path are combined into one mesh output.
- Different paths produce separate mesh outputs.
- The last segment identifies the mesh GameObject; earlier segments define parents.
- Matching parents are shared within the same output part.
- When every path shares its first segment, the existing output object becomes that segment. Otherwise the normal output object remains as a container.
- Geometry splitting retains original face/vertex indices for materials and attributes.
- Existing mesh-generation, collision, and LOD routines are used for each selected path.
- Path-output cleanup, visibility, recursive baking, and root/child material reset handling were added.

Path-generated objects are rebuilt on recook. Manual child edits and material overrides are not preserved by this generation branch.

### Stage 4 — Standard attributes and groups per output

Changed attribute application so separately generated objects can have different properties.

- Added source-ownership records for mesh primitives/points/vertices and prefab instance points.
- Added a per-phase attribute reader that selects values from an output's own source elements.
- Routed tags, layers, static flags, scripts, and stored attributes through that selection.
- Prevented mesh-parent properties from recursively overwriting separate mesh outputs.
- Added per-mesh `unity_mesh_readable` lookup before mesh upload.
- Corrected point/detail lookup for prefab material and collision-asset overrides.
- Made `unity_use_instance_flags` selectable per prefab point, with detail fallback.
- Kept collision-only path outputs enabled according to part visibility, despite having no renderer.
- Gave separate collision groups on one mesh path separate collider components, including repeated collider types.
- Added cleanup for script/store components owned by the new mesh-generation branch.
- Extended bake handling for node flags, scoped scripts/stores, collider components/meshes, and prefab renderer material overrides.

These changes preserve the existing generators' supported features and restrictions; they do not add behavior for every arbitrary attribute or group name.

### Stage 5 — Packed-primitive instances

Extended `unity_instance_parent`, `unity_instance_name`, and `unity_instance_suffix` to packed-primitive instances.

- Added point → primitive → detail lookup on packed instancer parts.
- Indexed values by instance transform, not by prototype-part index.
- Added validation against the number of instance transforms.
- Reused the prefab naming rules and parent hierarchy builder.
- Added explicit packed-instance references so custom names do not defeat recook cleanup.
- Cleanup destroys the generated copies without destroying shared prototype meshes.
- Added packed-instance scopes for tags, layers, static flags, scripts, and stored attributes.
- Extended recursive baking for packed output trees.
- Added `unity_split_attr` fallback grouping when `unity_instance_parent` is absent.

Packed instances continue to obtain material and collision geometry from their prototypes. Prefab-style material replacement and collision-asset replacement were not added to packed primitives.

### Compatibility review — Current finding

The absence of custom attributes does not guarantee stock-plugin behavior. This review changed the documentation, not the implementation. Strict opt-in gating remains pending.

---

## 2. Attribute reference

All four custom attributes are **scalar strings**. They are geometry attributes, not new HDA UI parameters or plugin settings.

| Attribute | `unity_instance` prefabs | Packed instances | Ordinary generated meshes |
|---|---|---|---|
| `unity_instance_parent` | Point | Point → primitive → detail | Not used for mesh-path generation. |
| `unity_instance_name` | Point | Point → primitive → detail | Not used for mesh-path generation. |
| `unity_instance_suffix` | Point | Point → primitive → detail | Not used for mesh-path generation. |
| `unity_path` | Not a prefab hierarchy attribute. | Does not replace the packed-instance naming attributes; may organize a generated mesh prototype. | Primitive |

The arrows indicate owner lookup order, not attribute promotion. In particular, the three custom **prefab** attributes remain point-only; their packed equivalents additionally accept primitive and detail ownership.

### `unity_instance_parent`

```c
s@unity_instance_parent = "environment/vegetation/trees";
```

The instance is placed under `environment → vegetation → trees`, beneath its generated instancer output.

Paths are local to that output. Identical paths on separate output parts do not merge into a single asset-wide group. Leading, trailing, and repeated `/` separators are ignored. Names are case-sensitive. `/` is the separator; backslashes are not treated as hierarchy separators.

An existing, valid attribute with an empty value leaves that instance directly under the output and still takes precedence over `unity_split_attr`. If the attribute is absent or invalid, the applicable split-attribute fallback can be used.

### `unity_instance_name` and `unity_instance_suffix`

For a source named `Tree`:

| Name value | Suffix value | Result |
|---|---|---|
| `Oak` | Empty/absent | `Oak` |
| Empty/absent | `_large` | `Tree_large` |
| `Oak` | `_large` | `Oak_large` |
| Empty/absent | Empty/absent | Existing plugin-generated name. |

Custom naming overrides `instance_prefix`. A suffix is appended exactly as supplied, so include `_`, `-`, or a space if wanted. Duplicate custom names are allowed.

For packed copies, “source name” means the prototype's generated GameObject name. For prefab copies, it means the source prefab/GameObject name. The final name is applied to the instance root only.

### `unity_path`

Set this on every primitive that belongs to the intended mesh output:

```c
s@unity_path = "parent/child/sphere_01";
```

This produces `parent → child → sphere_01`, with the mesh on `sphere_01`. A single value of `sphere_01` names the output directly, without adding parent groups.

| Primitive path values in one part | Result |
|---|---|
| All `props/sphere_01` | Output root becomes `props`; mesh child is `sphere_01`. |
| `props/sphere_01`, `props/cube_01` | Shared `props` root with two mesh children. |
| `trees/oak`, `rocks/granite` | Normal output container remains; two separate path branches are created. |
| Empty values mixed with nonempty paths | Empty-path geometry remains on the normal output object; other geometry uses its paths. |
| Missing, invalid, or entirely empty attribute | Normal mesh generation is used. This does not disable unrelated patch behavior. |

Paths share the same slash normalization and case sensitivity as `unity_instance_parent`. Primitives sharing a path are combined, even if they are disconnected. A path node can itself contain geometry as well as child paths. Avoid using a generated LOD child name, such as `lod0`, as a separate path child of the same LOD-owning node.

---

## 3. Examples

### Prefab instances — Point Wrangle

Use alongside the existing `unity_instance` setup:

```c
s@unity_instance = "Assets/Prefabs/Tree.prefab";
s@unity_instance_parent = "environment/trees";
s@unity_instance_name = sprintf("tree_%03d", @ptnum);
s@unity_instance_suffix = "_summer";
```

Point zero generates `tree_000_summer` under `environment/trees`. The example prefab asset must exist in the Unity project.

### Packed instances — Point Wrangle on the packed output

```c
s@unity_instance_parent = "environment/rocks";
s@unity_instance_name = sprintf("rock_%03d", @ptnum);
s@unity_instance_suffix = "_large";
```

Author these on the outer packed instances, for example after Copy to Points. If the HDA exports primitive attributes instead, use a Primitive Wrangle and replace `@ptnum` with `@primnum` for numbering. Values authored only on polygons inside the packed geometry do not necessarily become attributes of the outer instancer.

Point/primitive values must match the cooked instance-transform count. Detail values are broadcast. A mismatched owner is warned about and skipped, rather than guessed. An existing empty value does not fall back to another owner.

One packed source can export several prototype parts. Each part is copied for each transform, and all those copies use that transform's attribute values. An exact custom name can therefore repeat across the parts. Suffix-only naming retains their different prototype names.

Nested packed instancers process their own attributes at each exposed instancer level. The cooked HAPI instancing mode determines which levels and attributes are available.

### Different mesh properties — Primitive Wrangle

Assume `sphere_prims` is a primitive group identifying the sphere:

```c
if (inprimgroup(0, "sphere_prims", @primnum))
{
    s@unity_path = "props/sphere_01";
    s@unity_tag = "Sphere";
    s@unity_layer = "Props";
    i@unity_static = 1;
}
else
{
    s@unity_path = "props/wall_01";
    s@unity_tag = "Wall";
    s@unity_layer = "Environment";
    i@unity_static = 0;
}
```

Create these tags and layers in Unity before cooking. Assign collision-group membership separately on the relevant primitives. Use distinct paths when objects require different object-level properties.

---

## 4. Standard attributes and groups

### Property ownership

| Output | Scalar-property lookup order |
|---|---|
| `unity_path` mesh | Primitive → point → vertex → detail. |
| `unity_instance` prefab | Point → detail. |
| Packed instance | Point → primitive → detail, with instance-count checks. |

This table concerns the scoped property reader; material, geometry and LOD processing retain their own native rules. A more specific existing empty string is explicit and does not mean “use the detail default.”

A GameObject can have only one tag, layer, or static setting. If source elements combined into one mesh path disagree on a scalar property, the patch warns and uses the first selected source element. Per-face materials and per-point/per-vertex geometry attributes can still vary within one mesh.

Mesh flags apply to the mesh node and its own generated LOD renderers without overwriting other mesh outputs. Instance flags apply recursively within that instance's copied hierarchy. When `unity_use_instance_flags = 1`, the source tag, layer and exact static flags are preserved on each instance and its descendants; instance tag/layer/static attributes do not override them. Naming, hierarchy and other output attributes remain active.

### Feature coverage

| Feature | Current handling and boundary |
|---|---|
| `unity_tag`, `unity_layer`, `unity_static` | Selected per output. Tags and named layers must already exist in Unity. |
| `unity_script` | Selected per output and attached/invoked on the mesh or instance root using the existing script syntax. |
| `hengine_attr_store` | Attribute-name list selected per output; stored int, float and string arrays are filtered to the output's source indices, preserving tuples. |
| `unity_mesh_readable` | Selected before generated mesh upload. Editable-mesh fallback retained. Does not change imported prefab mesh assets. |
| Mesh materials / `unity_material` | Native per-face/submesh generation retained through path splitting. |
| Prefab `unity_material` override | Point/detail lookup. Existing root `MeshRenderer` and single-material-slot restriction remains. |
| Packed-instance materials | Inherited from prototype geometry; no new per-copy material replacement. |
| `collision_geo` and rendered collision groups | Membership filtered to each mesh path; native supported collision-generation rules retained. |
| Convex, trigger and simple collision variants | Existing interpretations retained. Separate path collision groups receive independent collider components. |
| Collision-only path outputs | Collider visibility follows part visibility rather than renderer presence. |
| Prefab collision-asset string attribute | Selects a collision asset per point or through a detail default. |
| Packed-instance collisions | Prototype collision geometry is copied/shared as applicable; no new prefab-style collision-asset override. |
| LOD groups / `lod_screensizes` | Native generation per mesh path. Screen-size settings retain their existing detail scope. |
| `P`, `N`, UV sets, `Cd`, alpha and tangents | Original indexed geometry data passes through the existing generators. |
| `unity_use_instance_flags` | Point/detail lookup for prefabs and point/primitive/detail for packed instances. A value of 1 preserves source tag/layer/static flags, taking precedence over instance flag attributes. |
| `instance_prefix` | Used by normal naming when custom name and suffix are both empty/absent. |
| `unity_split_attr` | Fallback instance grouping when a valid custom parent attribute does not take precedence; packed fallback is an added behavior. |

Stored arrays retain source-element order, not Unity's final vertex order after splitting or deduplication. Shared points naturally share point attributes; author primitive properties when meshes on opposite sides of a shared point need different values.

The patch does not turn terrain/input-only attributes into mesh properties, add arbitrary custom-attribute behavior, or extend `unity_path` to PDG/GeoSync, terrain, or curves. Native unsupported combinations remain unsupported.

---

## 5. Recooking, transforms and baking

### Recooking and ownership

Generated parents and packed copies are tracked by references rather than relying solely on generated names. These records are serialized for editor reloads. Packed-copy cleanup preserves shared prototype meshes.

Path-generated meshes are rebuilt on recook. Author persistent settings in Houdini: manual child edits and material overrides are not preserved in this branch. Owned script/store components are removed when an old mesh output is rebuilt, including when its root becomes a grouping parent.

### Transforms

Custom parent groups have identity local transforms. Instances receive the existing Houdini-to-Unity transform conversion under those groups. Custom naming does not change geometry or transforms. Nonuniform scale, rotation, nested packed transforms, and recooking still require scene validation.

### Baking

The source now includes recursive traversal for generated parent/path/packed trees, per-node flag copying, scoped script/store copying, and collision component/mesh copying. Prefab baking retains the native prefab-instantiation path and transfers instance flags and renderer material overrides.

Existing root bake-name conventions still apply; custom descendant naming does not remove the plugin's normal root bake suffixes. Baking behavior has not yet been runtime-verified in Unity.

---

## 6. Behavior when custom attributes are absent

**The current patch is not a drop-in guarantee of identical stock behavior.**

| Area | Behavior without our custom attributes |
|---|---|
| Custom name and suffix | Falls back to the existing naming function. |
| Custom instance parent | No custom path groups; applicable split-attribute behavior can still run. |
| Mesh-path splitting | Not activated by a missing/invalid/all-empty `unity_path`. |
| Prefab and packed properties | New per-output handling still runs for these instance types. |
| Packed cleanup | Explicit copy tracking still runs. |
| Packed split grouping | Added `unity_split_attr` fallback can still change hierarchy. |
| Baking | Some modified flag, component and recursive-copy paths still run. |
| Material reset | Root material overrides are now reset along with registered child outputs. |

An HDA using only built-in attributes may therefore behave differently. Removing custom attributes does not revert the plugin source. Returning to stock behavior requires restoring the original plugin, or implementing and validating explicit gating of all changed paths.

**Pending, not implemented:** activate extensions only when the relevant custom attributes exist and preserve the original paths otherwise. No compatibility switch or global opt-in setting currently exists.

