#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HoudiniEngineUnity
{
    // One private input SOP per opted-in HDA. Never adopt a node from a preset:
    // it may belong to the source HDA after duplication.
    internal sealed class HEU_PrefabBoundsInput
    {
        private const string Parameter = "unity_prefab_metadata";
        private readonly HEU_SessionBase _session;
        private readonly int _asset;
        private int _input = -1;
        private int _unique;
        private bool _absent;
        private bool _validated;

        internal HEU_PrefabBoundsInput(HEU_SessionBase session, int asset)
        {
            _session = session;
            _asset = asset;
        }

        internal void Release(HEU_SessionBase session)
        {
            if (_input >= 0 && session == _session && session.IsNodeValid(_input, _unique))
            {
                HAPI_NodeInfo info = new HAPI_NodeInfo();
                if (session.GetNodeInfo(_input, ref info))
                    session.DeleteNode(info.type == HAPI_NodeType.HAPI_NODETYPE_SOP && info.parentId >= 0
                        ? info.parentId : _input);
            }
            _input = -1;
        }

        internal void Refresh()
        {
            if (_absent) return;
            if (!TryRefresh())
            {
                // Metadata is optional. Do not abort the rebuild before Unity can
                // restore its saved preset, or leave a previous lookup connected.
                HEU_Logger.LogWarning("Could not refresh unity_prefab_metadata on HDA node " + _asset
                    + ". Continuing without prefab bounds.");
                if (_validated) Disconnect();
            }
        }

        private void Disconnect()
        {
            // A restored preset can reference another HDA's input. Disconnect
            // this parameter, but only release a node created by this instance.
            if (!_session.SetParamNodeValue(_asset, Parameter, -1))
                HEU_Logger.LogWarning("Could not disconnect unity_prefab_metadata on HDA node " + _asset);
            Release(_session);
        }

        private bool TryRefresh()
        {
            int id;
            if (!_session.GetParmIDFromName(_asset, Parameter, out id) || id < 0)
            {
                _absent = true;
                return true;
            }

            // Read the live layout after multiparm operations and preset restoration.
            HAPI_NodeInfo node = new HAPI_NodeInfo();
            if (!_session.GetNodeInfo(_asset, ref node)) return false;
            var parms = new HAPI_ParmInfo[node.parmCount];
            if (!HEU_GeneralUtility.GetArray1Arg(_asset, _session.GetParams, parms, 0, parms.Length))
                return false;
            int index = System.Array.FindIndex(parms, p => p.id == id);
            if (index < 0) return false;
            if (parms[index].type != HAPI_ParmType.HAPI_PARMTYPE_NODE || !parms[index].invisible
                || (parms[index].inputNodeType & HAPI_NodeType.HAPI_NODETYPE_SOP) == 0)
            {
                HEU_Logger.LogWarning("Prefab metadata requires a hidden Operator Path (SOP) named " + Parameter + ".");
                _absent = true;
                return true;
            }

            _validated = true;
            var paths = new List<string>();
            var seen = new HashSet<string>();
            var mins = new List<Vector3>();
            var maxs = new List<Vector3>();
            var scales = new List<Vector3>();
            foreach (var parm in parms)
            {
                if (parm.type != HAPI_ParmType.HAPI_PARMTYPE_STRING || parm.tagCount == 0) continue;
                bool tagged = false;
                if (!_session.ParmHasTag(_asset, parm.id, "heuassetpath", ref tagged)) return false;
                if (!tagged) continue;
                string name = HEU_SessionManager.GetString(parm.nameSH, _session);
                for (int i = 0; i < parm.size; ++i)
                {
                    int handle;
                    if (!_session.GetParamStringValue(_asset, name, i, out handle)) return false;
                    string path = HEU_SessionManager.GetString(handle, _session);
                    if (string.IsNullOrEmpty(path) || !seen.Add(path)
                        || (!path.StartsWith("Assets/", System.StringComparison.OrdinalIgnoreCase)
                            && !path.StartsWith("Packages/", System.StringComparison.OrdinalIgnoreCase))) continue;
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab == null) continue;

                    Bounds bounds = new Bounds();
                    bool found = false;
                    CollectBounds(prefab.transform, Matrix4x4.identity, ref bounds, ref found);
                    if (!found) continue;
                    paths.Add(path);
                    // Reflect X into Houdini coordinates and exchange the endpoints.
                    mins.Add(new Vector3(-bounds.max.x, bounds.min.y, bounds.min.z));
                    maxs.Add(new Vector3(-bounds.min.x, bounds.max.y, bounds.max.z));
                    scales.Add(prefab.transform.localScale);
                }
            }

            // The first cook during rebuild sees defaults, not the saved multiparms.
            // No valid paths means no input, not a mesh without positions.
            if (paths.Count == 0)
            {
                Disconnect();
                return true;
            }

            if (_input < 0 || !_session.IsNodeValid(_input, _unique))
            {
                int created;
                if (!_session.CreateInputNode(out created, "unity_prefab_metadata")) return false;
                HAPI_NodeInfo info = new HAPI_NodeInfo();
                if (!_session.GetNodeInfo(created, ref info))
                {
                    _session.DeleteNode(created);
                    return false;
                }
                _input = created;
                _unique = info.uniqueHoudiniNodeId;
            }

            var geo = new HAPI_GeoInfo();
            if (!_session.GetDisplayGeoInfo(_input, ref geo)) return false;
            int sop = geo.nodeId;
            var part = new HAPI_PartInfo();
            part.init();
            part.id = 0;
            part.type = HAPI_PartType.HAPI_PARTTYPE_MESH;
            part.pointCount = paths.Count;
            part.pointAttributeCount = 5;
            if (!_session.SetPartInfo(sop, 0, ref part)) return false;
            if (!HEU_InputMeshUtility.SetMeshPointAttribute(_session, sop, 0, "P", 3,
                    new Vector3[paths.Count], ref part, false)
                || !HEU_InputMeshUtility.SetMeshPointAttribute(_session, sop, 0, "unity_prefab_path",
                    paths.ToArray(), ref part)
                || !HEU_InputMeshUtility.SetMeshPointAttribute(_session, sop, 0, "unity_bbox_min", 3,
                    mins.ToArray(), ref part, false)
                || !HEU_InputMeshUtility.SetMeshPointAttribute(_session, sop, 0, "unity_bbox_max", 3,
                    maxs.ToArray(), ref part, false)
                || !HEU_InputMeshUtility.SetMeshPointAttribute(_session, sop, 0, "unity_prefab_scale", 3,
                    scales.ToArray(), ref part, false))
            {
                _session.RevertGeo(sop);
                return false;
            }
            if (!_session.CommitGeo(sop))
            {
                HEU_Logger.LogWarning("Prefab metadata commit failed on SOP " + sop + " for "
                    + paths.Count + " unique prefab(s) on HDA node " + _asset + ".");
                return false;
            }
            return _session.SetParamNodeValue(_asset, Parameter, sop);
        }

        // Accumulate the child transforms without ever inverting the root scale.
        private static void CollectBounds(Transform current, Matrix4x4 toRoot, ref Bounds total, ref bool found)
        {
            var filter = current.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null && current.GetComponent<MeshRenderer>() != null)
                Include(filter.sharedMesh.bounds, toRoot, ref total, ref found);
            var skin = current.GetComponent<SkinnedMeshRenderer>();
            if (skin != null && skin.sharedMesh != null)
                Include(skin.localBounds, toRoot, ref total, ref found);

            foreach (Transform child in current)
            {
                var local = Matrix4x4.TRS(child.localPosition, child.localRotation, child.localScale);
                CollectBounds(child, toRoot * local, ref total, ref found);
            }
        }

        private static void Include(Bounds bounds, Matrix4x4 toRoot, ref Bounds total, ref bool found)
        {
            Vector3 min = bounds.min, max = bounds.max;
            for (int i = 0; i < 8; ++i)
            {
                var corner = new Vector3((i & 1) == 0 ? min.x : max.x,
                    (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                Vector3 point = toRoot.MultiplyPoint3x4(corner);
                if (!found) total = new Bounds(point, Vector3.zero);
                else total.Encapsulate(point);
                found = true;
            }
        }
    }
}
#endif
