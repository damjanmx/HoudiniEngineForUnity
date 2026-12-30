# Houdini Engine for Unity — Custom Fork

Customizations maintained by Nikola Damjanov, based on SideFX Houdini Engine for Unity **22.0.508**. [Merge report](Documentation/MERGE_508.md) · [Test checklist](Documentation/testing.md)

## Unity project paths

Use `$UNITY_PROJECT` for paths starting with `Assets/` and `$UNITY_ASSETS` for paths relative to that folder. The Unity Editor sets both when initializing Houdini Engine. [File parameter examples](Documentation/CHANGELOG_AND_GUIDE.md#unity-project-paths)

## Prefab bounds without importing meshes

Add a hidden **Operator Path** parameter named `unity_prefab_metadata` (SOP filter) to the HDA. Point an internal Object Merge at it with Transform set to **None**. In Unity, each distinct prefab selected through a `heuassetpath` string contributes one lookup point with `unity_bbox_min`, `unity_bbox_max` and `unity_prefab_scale`. Match by `unity_prefab_path`. See [setup and spline scaling](Documentation/CHANGELOG_AND_GUIDE.md#prefab-bounds).

## Duplicate HDA

New duplicates use their own generated asset name (for example `golf_course_zone_1_7`), so their scene name and baked prefab base name agree. The old `_copy` naming override is removed.

The 16 October correction restores the parameter layout without cooking before the input assignments are copied. This addresses the premature parameter-layout cook failure in the first duplication patch. Unity retesting is pending.

The inspector **Duplicate** button now restores current parameters, multiparm input layout, input references and offsets, input settings, instance overrides and the custom bake options. The duplicate keeps the source transform and parent, with its own Houdini connections and editable lists. Referenced input objects remain shared references. The duplicate starts with an empty bake target list; the original HDA retains its targets. See [Duplicate HDA documentation](Documentation/DUPLICATE_HDA_README.md) for scope and testing.

## Changes and usage

These attributes control the names and hierarchy of generated Unity GameObjects. Use scalar string attributes in Houdini.

| Attribute | Where to author it | Result |
| --- | --- | --- |
| `unity_instance_parent` | Prefab instancer points; packed instance points, primitives or detail | Creates a parent hierarchy relative to the instancer output. `vegetation/trees` places the instance under `trees`, beneath `vegetation`. |
| `unity_instance_name` | Prefab instancer points; packed instance points, primitives or detail | Sets the instance root's name. |
| `unity_instance_suffix` | Prefab instancer points; packed instance points, primitives or detail | Appends text verbatim to the source prefab/prototype name, or to `unity_instance_name` when both are supplied. |
| `unity_path` | Mesh primitives | Splits generated mesh output by path and sets its hierarchy. `parent/child/sphere_01` creates a mesh object named `sphere_01` under `child`, beneath `parent`. |

For prefab instances, use a Point Wrangle on the instancer points:

```c
s@unity_instance_parent = "vegetation/trees";
s@unity_instance_name = sprintf("tree_%03d", @ptnum);
s@unity_instance_suffix = "_summer";
i@unity_use_instance_flags = 1;
```

The first instance is named `tree_000_summer`. Leave the custom name empty to append the suffix to the original prefab name. Separators and uniqueness counters are not added automatically.

For packed instances, put the naming and parent attributes on the outer instances. Lookup order is point, primitive, then detail. Point and primitive attribute counts must match the exported instance transform count; detail values apply to every instance.

For generated meshes, use a Primitive Wrangle:

```c
s@unity_path = "environment/props/sphere_01";
```

Primitives sharing a path form the same mesh output. Give different paths to objects that need different object-level properties. Shared parent paths are reused within the same output part.

## Ramp Inspector

With auto-cook off, edit multiple keys in the curve or gradient popup, then press **Recook** once. Other parameters remain available while the resized ramp’s numeric rows wait for Recook.

Float and color ramps keep at least one point. The last point’s x button is disabled. With one point, + copies its value or color to a distinct position. Use the numeric row for a single color point; the gradient editor appears with two points. Graph edits synchronize the full set of keys, including multi-key insertions and deletions. If overlapping positions prevent graph editing, separate them in the numeric rows and recook. Failed structural edits stop further writes to that ramp and attempt to restore its previous points. Check the Console and the recooked rows if a write fails. See the [ramp checks](Documentation/testing.md) for Unity verification.

Scene refreshes and Inspector initialization no longer request Scene view focus while editing ramps.

Ramp dropdowns reflect graph edits before cooking. Moving a key across another keeps its interpolation when the original point can be identified. Identical or simultaneous edits can be ambiguous; check the dropdowns for exact Houdini modes.

Use **+** or insert a single graph key to copy the preceding point’s interpolation (the first point’s if inserted before it). A paste adding one key while retaining all original positions looks like a single insertion. Bulk edits use the graph’s modes for unmatched points. Changing the global gradient mode applies to all color keys.

## Instance cleanup on recook

Recooking replaces tracked prefab copies and generated groups even when instance names or paths change. No new attributes are required. If an older plugin already left untracked duplicates, rebuild once before testing.

## Existing attributes and groups

Generated outputs resolve properties from their own source elements, including `unity_tag`, `unity_layer`, `unity_static`, scripts and stored attributes. Mesh generation retains material, collision-group and LOD processing, including groups such as `collision_geo`.

With `i@unity_use_instance_flags = 1;`, prefab and packed instances preserve source tags, layers and individual static flags, including different settings on descendants. Instancer `unity_tag`, `unity_layer` and `unity_static` values are skipped for those instances. Custom names, suffixes and parenting still apply. Use `0` to allow instance flag overrides.

Packed instances retain source prototype materials and collision geometry; this fork does not add prefab-style material or collision-asset replacement to packed instances. Ordinary non-instance meshes using `unity_path` continue to resolve their own attributes.

## Multiparm asset drag and drop

With **Parameter Change** off, review pending filenames below the existing rows. Drop more assets or cancel the pending list changes. Press **Recook** to create the new rows.

Drag several Project assets onto a multiparm’s **Drop assets here to add entries** area to append one entry per asset path. Press **Clear** to remove every row in that list, including its weights. Each list is independent; other fields use their HDA defaults. Supports one scalar `heuassetpath` string field per entry. See [usage and limitations](Documentation/MULTIPARM_ASSET_DROP_README.md).

## Component profiles

Assigning a template prefab automatically selects all supported root components. Untick any you do not need; protected geometry components remain excluded.

Template component settings are copied during cooking and baking, including nested serialized values. The serialized-property iteration issue found during testing has been fixed.

Create **Houdini Engine > Component Profile** assets from a template prefab and select configured root components to copy. Reference them with `unity_component_profile` for individual outputs or detail `unity_component_profile_root` for the baked prefab root. Profiles default to **Overwrite Settings**; **Keep Existing** preserves settings on components already present while adding missing ones. Component references are remapped to the generated counterparts. See [setup, usage and limitations](Documentation/COMPONENT_PROFILES_README.md).

Profiles also provide **Attribute Bindings**: select a component property and bind a `unity_cp_` Houdini attribute to it. Values follow each output’s attribute scope; root bindings read detail only. See [binding usage and supported types](Documentation/COMPONENT_PROFILE_BINDINGS_README.md).

## Baked prefab root attributes

Use detail strings `unity_layer_root` to assign a layer to the baked root and all descendants, and `unity_script_root` to attach scripts to the baked root. Both apply to new prefab bakes and prefab updates. See [usage and precedence](Documentation/PREFAB_ROOT_ATTRIBUTES_README.md).

## Prefab bake location

Enable **Bake To The Scene Folder** to create new prefabs and their generated resource folders under `HdaBakedData` beside the active saved scene. It defaults to off. **Delete All Baked Folders** defaults to **off**: updates overwrite matching generated files while retaining unrelated and unused files. Turning it on restores the original resource-folder cleanup. Both settings persist per HDA; existing targets continue to update in place. See [bake settings](Documentation/BAKE_UPDATE_README.md).

## Bake workflow and prefab names

**Add Prefab To Scene**, enabled by default beneath **Add _prefab Suffix**, places a newly baked prefab in the HDA’s scene and deactivates the HDA after successful placement. Only the **Bake Prefab** button performs this action; updates remain unchanged. Disable the toggle to keep asset-only baking.

Use the string detail attribute **`unity_asset_name_suffix`** to insert custom text after the asset name and before the optional `_prefab` suffix. For example, `s@unity_asset_name_suffix = "_large";` produces `Bridge_1_2_large_prefab.prefab`. Missing or empty preserves current naming. Applies to new prefab bakes; existing targets retain their filenames. See [naming details](Documentation/UNITY_ASSET_NAME_SUFFIX_README.md).

The **Bake** section opens expanded by default, including once for existing HDAs. You can still collapse it afterward. A successful new prefab bake automatically appends that prefab to the HDA's update target list, preserving existing entries. Review the list before updating multiple baked variants.

Under **Bake Options**, **Add _prefab Suffix** defaults to **on**. New prefab filenames and root names receive `_prefab`; an existing exact suffix is not doubled. Turning it off restores the previous naming behavior. The setting persists, and changing it does not rename previously baked prefabs.

Prefab output GameObjects retain their cooked names without an added `_bakedClone`. Mesh `(Clone)` names remain unchanged. The top-level prefab root follows the prefab naming convention.

Updating a Project prefab now saves its resources and prefab, then forces a synchronous prefab reimport and reload. This addresses stale mesh/material references after updating a prefab asset from the Project window. See [bake settings and naming](Documentation/BAKE_UPDATE_README.md) and [prefab update details](Documentation/PROJECT_PREFAB_UPDATE_FIX.md).

## Input defaults

Drag multiple GameObjects onto **Drop objects here to add inputs** in any Input Node. Each compatible object gets its own slot. Empty slots fill first. With **Parameter Change** off, press **Recook** to update the output.

Input node headings use larger, bold text with higher contrast: white in the dark theme and near-black in the light theme. A full-width gray strip behind each title uses `#505050` in dark mode and `#BDBDBD` in light mode, with 8 px horizontal and 4 px vertical padding.

Input Nodes start with one slot. **INSTANCE INPUTS** starts collapsed on new HDAs. New **Instance Inputs** override lists start empty; generated instances use their HDA source until an override is added manually. Existing saved overrides are preserved. See [input defaults](Documentation/INPUT_DEFAULT_SLOT_README.md).

## Changed defaults

| Setting | Custom default |
| --- | --- |
| Generate Tangents | Off (`false`) |
| Generate Mesh Using Points | On (`true`) |
| Spline Sampling Resolution | `12.0` |
| Bake foldout | Expanded |
| Add _prefab Suffix | On |

Generation defaults apply to newly created instances; existing saved values remain. Bake expands once for existing HDAs, then respects your foldout choice. The suffix toggle is enabled by default and retains your chosen value.

## Unity compatibility

Player compilation uses an explicitly qualified `System.StringSplitOptions`, avoiding reliance on an editor-only namespace import.

Removed an unused Codice namespace import that caused player-build compilation failures when that optional version-control dependency was unavailable.

Assembly discovery uses `UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()` on Unity 6.6 or newer, with `AppDomain.CurrentDomain.GetAssemblies()` retained for earlier versions.

## Documentation and current limitations

Custom documentation is collected in [Documentation](Documentation/). See the [full changelog and usage guide](Documentation/CHANGELOG_AND_GUIDE.md) and [instance flag behavior](Documentation/INSTANCE_FLAGS_README.md).

- `unity_path` support targets regular HDA mesh generation; terrain, curves, PDG and GeoSync are outside this extension's scope.
- Generated path hierarchies are rebuilt on recook. Manual edits to generated children and material overrides may not persist.
- The integration is not yet fully opt-in: some instancer processing differs from upstream even when custom attributes are absent.
- On 13 October 2026, the maintainer reported that the complete test round passed, including the baked-root binding variant. This records testing in that project, not a guarantee for every Unity version or asset configuration.


Based on SideFX Houdini Engine for Unity. Original copyright and license terms remain in [LICENSE.md](LICENSE.md).
