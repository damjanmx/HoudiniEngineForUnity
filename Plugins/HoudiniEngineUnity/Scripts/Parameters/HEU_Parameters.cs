/*
 * Copyright (c) <2020> Side Effects Software Inc.
 * All rights reserved.
 *
 * Redistribution and use in source and binary forms, with or without
 * modification, are permitted provided that the following conditions are met:
 *
 * 1. Redistributions of source code must retain the above copyright notice,
 *    this list of conditions and the following disclaimer.
 *
 * 2. The name of Side Effects Software may not be used to endorse or
 *    promote products derived from this software without specific prior
 *    written permission.
 *
 * THIS SOFTWARE IS PROVIDED BY SIDE EFFECTS SOFTWARE "AS IS" AND ANY EXPRESS
 * OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES
 * OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED.  IN
 * NO EVENT SHALL SIDE EFFECTS SOFTWARE BE LIABLE FOR ANY DIRECT, INDIRECT,
 * INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT
 * LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA,
 * OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF
 * LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING
 * NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE,
 * EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
 */

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;


namespace HoudiniEngineUnity
{
    /////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // Typedefs (copy these from HEU_Common.cs)
    using HAPI_NodeId = System.Int32;
    using HAPI_StringHandle = System.Int32;
    using HAPI_ParmId = System.Int32;
    using HAPI_PartId = System.Int32;


    /// <summary>
    /// Holds all parameter data for an asset.
    /// </summary>
    public class HEU_Parameters : ScriptableObject, IHEU_Parameters, IHEU_HoudiniAssetSubcomponent, IEquivable<HEU_Parameters>
    {
        // PUBLIC FIELDS ================================================================

        /// <inheritdoc />
        public HEU_HoudiniAsset ParentAsset
        {
            get { return _parentAsset; }
        }

        /// <inheritdoc />
        public bool ShowParameters
        {
            get { return _showParameters; }
            set { _showParameters = value; }
        }

        /// <inheritdoc />
        public HAPI_NodeId NodeID
        {
            get { return _nodeID; }
            internal set { _nodeID = value; }
        }

        /// <inheritdoc />
        public List<int> RootParameters
        {
            get { return _rootParameters; }
        }

        /// <inheritdoc />
        public List<HEU_ParameterModifier> ParameterModifiers
        {
            get { return _parameterModifiers; }
        }

        // =======================================================================

        //	DATA ------------------------------------------------------------------------------------------------------

        [System.NonSerialized] private HAPI_NodeId _nodeID = HEU_Defines.HEU_INVALID_NODE_ID;

        [SerializeField] internal string _uiLabel = "ASSET PARAMETERS";

        [SerializeField] private int[] _paramInts;
        [SerializeField] private float[] _paramFloats;
        [SerializeField] private string[] _paramStrings;

        [SerializeField] private HAPI_ParmChoiceInfo[] _paramChoices;

        // Hierarychy list (for UI)		
        [SerializeField] private List<int> _rootParameters = new List<int>();

        [SerializeField] private List<HEU_ParameterData> _parameterList = new List<HEU_ParameterData>();

        [SerializeField] private List<HEU_ParameterModifier> _parameterModifiers = new List<HEU_ParameterModifier>();

        // If true, need to recreate the parameters by querying HAPI.
        // Should be called after inserting or removing an multiparm instance.
        [SerializeField] private bool _regenerateParameters;

        internal bool RequiresRegeneration
        {
            get { return _regenerateParameters; }
            set { _regenerateParameters = value; }
        }

        // Cache the parameter preset. This is reloaded back into Houdini after scene deserialization.
        [SerializeField] private byte[] _presetData;

        internal byte[] GetPresetData()
        {
            return _presetData;
        }

        internal void SetPresetData(byte[] data)
        {
            _presetData = data;
        }

        // Cache the defaul parameter preset when HDA is initially loaded. Used when resetting parameters.
        [SerializeField] private byte[] _defaultPresetData;

        internal byte[] GetDefaultPresetData()
        {
            return _defaultPresetData;
        }

        // Specifies whether the parameters are in a valid state to interact with Houdini
        [SerializeField] private bool _validParameters;


        // Disable the warning for unused variable. We're accessing this as a SerializedProperty.
#pragma warning disable 0414

        [SerializeField] [HideInInspector] private bool _showParameters = true;

#pragma warning restore 0414

        //[SerializeField]
        private bool _recacheUI = true;

        // Flag that the UI needs to be recached. Should be done whenever any of the parameters change.
        internal bool RecacheUI
        {
            get { return _recacheUI; }
            set { _recacheUI = value; }
        }

        [SerializeField] private HEU_HoudiniAsset _parentAsset;


        // PUBLIC FUNCTIONS ===============================================================================================

        /// <inheritdoc />
        public bool AreParametersValid()
        {
            return _validParameters;
        }

        /// <inheritdoc />
        public HEU_SessionBase GetSession()
        {
            if (_parentAsset != null)
            {
                return _parentAsset.GetAssetSession(true);
            }
            else
            {
                return HEU_SessionManager.GetOrCreateDefaultSession();
            }
        }

        /// <inheritdoc />
        public void Recook()
        {
            //RequiresRegeneration = true;

            if (_parentAsset != null) _parentAsset.RequestCook();
        }

        /// <inheritdoc />
        public List<HEU_ParameterData> GetParameters()
        {
            return _parameterList;
        }

        /// <inheritdoc />
        public HEU_ParameterData GetParameter(int listIndex)
        {
            if (listIndex >= 0 && listIndex < _parameterList.Count)
            {
                return _parameterList[listIndex];
            }

            return null;
        }

        /// <inheritdoc />
        public HEU_ParameterData GetParameter(string name)
        {
            foreach (HEU_ParameterData parameterData in _parameterList)
            {
                if (parameterData._name.Equals(name))
                {
                    return parameterData;
                }
            }

            return null;
        }

        public HEU_ParameterData GetParameterWithParmID(HAPI_ParmId parmID)
        {
            foreach (HEU_ParameterData parameterData in _parameterList)
            {
                if (parameterData.ParmID == parmID)
                {
                    return parameterData;
                }
            }

            return null;
        }

        /// <inheritdoc />
        public void RemoveParameter(int listIndex)
        {
            if (listIndex >= 0 && listIndex < _parameterList.Count)
            {
                _parameterList.RemoveAt(listIndex);
            }
        }

        /// <inheritdoc />
        public bool HaveParametersChanged()
        {
            if (!AreParametersValid())
            {
                return false;
            }

            // For the auto-cook on mouse release option, ignore changed parameters until it has been released
            if (HEU_PluginSettings.CookOnMouseUp && ParentAsset != null && ParentAsset.PendingAutoCookOnMouseRelease)
            {
                return false;
            }

            var invalidRamps = InvalidRampIDs(false);
            foreach (HEU_ParameterData parameterData in _parameterList)
            {
                if (invalidRamps != null && invalidRamps.Contains(parameterData.ParentID)) continue;
                // Compare parameter data value against the value from arrays

                switch (parameterData._parmInfo.type)
                {
                    case HAPI_ParmType.HAPI_PARMTYPE_INT:
                    case HAPI_ParmType.HAPI_PARMTYPE_BUTTON:
                    {
                        if (!HEU_GeneralUtility.DoArrayElementsMatch(_paramInts, parameterData._parmInfo.intValuesIndex, parameterData._intValues, 0,
                                parameterData.ParmSize))
                        {
                            return true;
                        }

                        break;
                    }
                    case HAPI_ParmType.HAPI_PARMTYPE_FLOAT:
                    {
                        if (!HEU_GeneralUtility.DoArrayElementsMatch(_paramFloats, parameterData._parmInfo.floatValuesIndex,
                                parameterData._floatValues, 0, parameterData.ParmSize))
                        {
                            return true;
                        }

                        break;
                    }
                    case HAPI_ParmType.HAPI_PARMTYPE_STRING:
                    case HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE:
                    case HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_DIR:
                    case HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_GEO:
                    case HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_IMAGE:
                    {
                        if (!HEU_GeneralUtility.DoArrayElementsMatch(_paramStrings, parameterData._parmInfo.stringValuesIndex,
                                parameterData._stringValues, 0, parameterData.ParmSize))
                        {
                            return true;
                        }

                        break;
                    }
                    case HAPI_ParmType.HAPI_PARMTYPE_TOGGLE:
                    {
                        if (_paramInts[parameterData._parmInfo.intValuesIndex] != Convert.ToInt32(parameterData._toggle))
                        {
                            return true;
                        }

                        break;
                    }
                    case HAPI_ParmType.HAPI_PARMTYPE_COLOR:
                    {
                        if (_paramFloats[parameterData._parmInfo.floatValuesIndex] != parameterData._color[0]
                            || _paramFloats[parameterData._parmInfo.floatValuesIndex + 1] != parameterData._color[1]
                            || _paramFloats[parameterData._parmInfo.floatValuesIndex + 2] != parameterData._color[2]
                            || (parameterData.ParmSize == 4 && _paramFloats[parameterData._parmInfo.floatValuesIndex + 3] != parameterData._color[3]))
                        {
                            return true;
                        }

                        break;
                    }
                    case HAPI_ParmType.HAPI_PARMTYPE_NODE:
                    {
                        if (parameterData._paramInputNode != null && (parameterData._paramInputNode.RequiresUpload ||
                                                                      parameterData._paramInputNode.HasInputNodeTransformChanged()))
                        {
                            return true;
                        }

                        break;
                    }
                    default:
                    {
                        // Unsupported type
                        break;
                    }
                    // TODO: add support for rest of types
                }
            }

            return false;
        }

        /// <inheritdoc />
        public bool ResetAllToDefault(bool bRecookAsset = false)
        {
            HEU_SessionBase session = GetSession();
            if (session != null)
            {
                ResetAllToDefault(session);
                if (bRecookAsset) Recook();

                return true;
            }
            else
            {
                return false;
            }
        }

        /// <inheritdoc />
        public bool SetFloatParameterValue(string parameterName, float value, int atIndex = 0, bool bRecookAsset = false)
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsFloat())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (paramData._floatValues == null || atIndex >= paramData._floatValues.Length)
            {
                HEU_Logger.LogWarningFormat("Parameter tuple index {0} is out of range (tuple size == {0}).", atIndex, paramData._floatValues.Length);
                return false;
            }

            paramData._floatValues[atIndex] = value;

            if (bRecookAsset) Recook();

            return true;
        }

        /// <inheritdoc />
        public bool GetFloatParameterValue(string parameterName, out float value, int atIndex = 0)
        {
            value = 0;

            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsFloat())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (paramData._floatValues == null || atIndex >= paramData._floatValues.Length)
            {
                HEU_Logger.LogWarningFormat("Parameter tuple index {0} is out of range (tuple size == {0}).", atIndex, paramData._floatValues.Length);
                return false;
            }

            value = paramData._floatValues[atIndex];
            return true;
        }

        /// <inheritdoc />
        public bool SetFloatParameterValues(string parameterName, float[] values, bool bRecookAsset = false)
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsFloat())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (values == null || values.Length != paramData._floatValues.Length)
            {
                HEU_Logger.LogWarningFormat("Incorrect number of values for {0}: Expected: {1}, Actual: {2}", parameterName,
                    paramData._floatValues.Length, values.Length);
                return false;
            }

            // Copy by value
            for (int i = 0; i < paramData._floatValues.Length; i++)
            {
                paramData._floatValues[i] = values[i];
            }

            if (bRecookAsset) Recook();

            return true;
        }

        /// <inheritdoc />
        public bool GetFloatParameterValues(string parameterName, out float[] values)
        {
            values = null;

            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsFloat())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            values = new float[paramData._floatValues.Length];

            // Copy by value
            for (int i = 0; i < paramData._floatValues.Length; i++)
            {
                values[i] = paramData._floatValues[i];
            }

            return true;
        }

        /// <inheritdoc />
        public bool SetColorParameterValue(string parameterName, Color value, bool bRecookAsset = false)
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsColor())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            paramData._color = value;

            if (bRecookAsset) Recook();

            return true;
        }

        /// <inheritdoc />
        public bool GetColorParameterValue(string parameterName, out Color value)
        {
            value = Color.white;

            HEU_ParameterData paramData = GetParameter(parameterName);

            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsColor())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            value = paramData._color;
            return true;
        }

        /// <inheritdoc />
        public bool SetIntParameterValue(string parameterName, int value, int atIndex = 0, bool bRecookAsset = false)
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsInt())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (paramData._intValues == null || atIndex >= paramData._intValues.Length)
            {
                HEU_Logger.LogWarningFormat("Parameter tuple index {0} is out of range (tuple size == {0}).", atIndex, paramData._intValues.Length);
                return false;
            }

            paramData._intValues[atIndex] = value;

            if (bRecookAsset) Recook();

            return true;
        }

        /// <inheritdoc />
        public bool GetIntParameterValue(string parameterName, out int value, int atIndex = 0)
        {
            value = 0;
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsInt())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (paramData._intValues == null || atIndex >= paramData._intValues.Length)
            {
                HEU_Logger.LogWarningFormat("Parameter tuple index {0} is out of range (tuple size == {0}).", atIndex, paramData._intValues.Length);
                return false;
            }

            value = paramData._intValues[atIndex];
            return true;
        }

        /// <inheritdoc />
        public bool SetIntParameterValues(string parameterName, int[] values, bool bRecookAsset = false)
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsInt())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (values == null || values.Length != paramData._intValues.Length)
            {
                HEU_Logger.LogWarningFormat("Incorrect number of values for {0}: Expected: {1}, Actual: {2}", parameterName,
                    paramData._intValues.Length, values.Length);
                return false;
            }

            // Copy by value
            for (int i = 0; i < paramData._intValues.Length; i++)
            {
                paramData._intValues[i] = values[i];
            }

            if (bRecookAsset) Recook();

            return true;
        }

        /// <inheritdoc />
        public bool GetIntParameterValues(string parameterName, out int[] values)
        {
            values = null;

            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsFloat())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            values = new int[paramData._intValues.Length];

            // Copy by value
            for (int i = 0; i < paramData._floatValues.Length; i++)
            {
                values[i] = paramData._intValues[i];
            }

            return true;
        }

        /// <inheritdoc />
        public bool SetChoiceParameterValue(string parameterName, int value, bool bRecookAsset = false)
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsInt() || paramData._parmInfo.scriptType == HAPI_PrmScriptType.HAPI_PRM_SCRIPT_TYPE_BUTTONSTRIP)
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (value <= 0 || value >= paramData._choiceIntValues.Length)
            {
                HEU_Logger.LogWarningFormat("{0}: choice is not the correct index!.", parameterName);
                return false;
            }

            paramData._intValues[0] = paramData._choiceIntValues[value];

            if (bRecookAsset) Recook();

            return true;
        }

        /// <inheritdoc />
        public bool GetChoiceParameterValue(string parameterName, out int value)
        {
            value = 0;
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsInt() || paramData._parmInfo.scriptType == HAPI_PrmScriptType.HAPI_PRM_SCRIPT_TYPE_BUTTONSTRIP)
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (value <= 0 || value >= paramData._choiceIntValues.Length)
            {
                HEU_Logger.LogWarningFormat("{0}: choice is not the correct index!.", parameterName);
                return false;
            }

            value = paramData._intValues[0];

            return true;
        }

        /// <inheritdoc />
        public bool SetBoolParameterValue(string parameterName, bool value, int atIndex = 0, bool bRecookAsset = false)
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsToggle())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            paramData._toggle = value;

            if (bRecookAsset) Recook();

            return true;
        }

        /// <inheritdoc />
        public bool GetBoolParameterValue(string parameterName, out bool value, int atIndex = 0)
        {
            value = false;

            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsToggle())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            value = paramData._toggle;
            return true;
        }

        /// <inheritdoc />
        public bool SetStringParameterValue(string parameterName, string value, int atIndex = 0, bool bRecookAsset = false)
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsString())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (paramData._stringValues == null || atIndex >= paramData._stringValues.Length)
            {
                HEU_Logger.LogWarningFormat("Parameter tuple index {0} is out of range (tuple size == {0}).", atIndex,
                    paramData._stringValues.Length);
                return false;
            }

            paramData._stringValues[atIndex] = value;

            if (bRecookAsset) Recook();

            return true;
        }

        /// <inheritdoc />
        public bool GetStringParameterValue(string parameterName, out string value, int atIndex = 0)
        {
            value = "";

            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsString() && !paramData.IsPathFile())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (paramData._stringValues == null || atIndex >= paramData._stringValues.Length)
            {
                HEU_Logger.LogWarningFormat("Parameter tuple index {0} is out of range (tuple size == {0}).", atIndex,
                    paramData._stringValues.Length);
                return false;
            }

            value = paramData._stringValues[atIndex];
            return true;
        }

        /// <inheritdoc />
        public bool SetStringParameterValues(string parameterName, string[] values, bool bRecookAsset = false)
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsString() && !paramData.IsPathFile())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (values == null || values.Length != paramData._stringValues.Length)
            {
                HEU_Logger.LogWarningFormat("Incorrect number of values for {0}: Expected: {1}, Actual: {2}", parameterName,
                    paramData._stringValues.Length, values.Length);
                return false;
            }

            // Copy by value
            for (int i = 0; i < paramData._stringValues.Length; i++)
            {
                paramData._stringValues[i] = values[i];
            }

            if (bRecookAsset) Recook();

            return true;
        }

        /// <inheritdoc />
        public bool GetStringParameterValues(string parameterName, out string[] values)
        {
            values = null;

            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsString())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            values = new string[paramData._stringValues.Length];

            // Copy by value
            for (int i = 0; i < paramData._stringValues.Length; i++)
            {
                values[i] = paramData._stringValues[i];
            }

            return true;
        }

        /// <inheritdoc />
        public bool SetAssetRefParameterValue(string parameterName, GameObject value, int atIndex = 0, bool bRecookAsset = false)
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (paramData._paramInputNode == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (atIndex < paramData._paramInputNode.NumInputEntries())
            {
                paramData._paramInputNode.SetInputEntry(atIndex, value);
            }
            else
            {
                paramData._paramInputNode.AddInputEntryAtEnd(value);
            }

            paramData._paramInputNode.RequiresUpload = true;
            if (bRecookAsset) Recook();

            return true;
        }

        /// <inheritdoc />
        public bool SetAssetRefParameterValues(string parameterName, GameObject[] values, bool bRecookAsset = false)
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (paramData._paramInputNode == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            for (int i = 0; i < values.Length; i++)
            {
                if (i < paramData._paramInputNode.NumInputEntries())
                {
                    paramData._paramInputNode.SetInputEntry(i, values[i]);
                }
                else
                {
                    paramData._paramInputNode.AddInputEntryAtEnd(values[i]);
                }
            }

            if (bRecookAsset) Recook();

            return true;
        }

        /// <inheritdoc />
        public bool GetAssetRefParameterValue(string parameterName, out GameObject value, int atIndex = 0)
        {
            value = null;

            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (paramData._paramInputNode == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            value = paramData._paramInputNode.GetInputEntryGameObject(atIndex);

            return true;
        }

        /// <inheritdoc />
        public bool GetAssetRefParameterValues(string parameterName, out GameObject[] values)
        {
            values = null;

            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (paramData._paramInputNode == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            int numEntries = paramData._paramInputNode.NumInputEntries();
            values = new GameObject[numEntries];

            for (int i = 0; i < numEntries; i++)
            {
                values[i] = paramData._paramInputNode.GetInputEntryGameObject(i);
            }

            return true;
        }

        /// <inheritdoc />
        public bool SetRampParameterNumPoints(string parameterName, int numPoints, bool bRecookAsset = false)
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsRamp())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }


            if (numPoints < 1) return false;
            int oldCount = paramData._parmInfo.instanceCount;

            if (oldCount == numPoints)
            {
                return true;
            }

            int first = paramData._parmInfo.instanceStartOffset;
            if (numPoints > oldCount)
                InsertInstanceToMultiParm(paramData._unityIndex, first + oldCount, numPoints - oldCount);
            else
                RemoveInstancesFromMultiParm(paramData._unityIndex, first + numPoints, oldCount - numPoints);

            if (bRecookAsset) Recook();

            return true;
        }

        /// <inheritdoc />
        public bool GetRampParameterNumPoints(string parameterName, out int numPoints)
        {
            numPoints = 0;

            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsRamp())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            numPoints = paramData._parmInfo.instanceCount;
            return true;
        }

        /// <inheritdoc />
        public bool SetFloatRampParameterPointValue(
            string parameterName,
            int pointIndex,
            float pointPosition,
            float pointValue,
            HEU_HoudiniRampInterpolationTypeWrapper interpolationType = HEU_HoudiniRampInterpolationTypeWrapper.LINEAR,
            bool bRecookAsset = false)
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsFloatRamp())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (paramData._childParameterIDs == null || paramData._childParameterIDs.Count < 3)
            {
                HEU_Logger.LogWarningFormat("{0}: subparameters are not found.", parameterName);
                return false;
            }

            // Return true if we can set at least one of them
            bool bResult = true;

            // For ramps, the number of instances is the number of points in the ramp
            // Each point can then have a number of parameters.
            int numPoints = paramData._parmInfo.instanceCount;
            int numParamsPerPoint = paramData._parmInfo.instanceLength;
            int pointID = pointIndex * numParamsPerPoint;

            if (pointID >= paramData._childParameterIDs.Count)
            {
                HEU_Logger.LogWarningFormat("{0}: subparameters are not found.", parameterName);
                return false;
            }

            int parmIndex = paramData._childParameterIDs[pointID];
            if (parmIndex + 2 >= _parameterList.Count)
            {
                HEU_Logger.LogWarningFormat("{0}: subparameters are not found.", parameterName);
                return false;
            }

            HEU_ParameterData paramDataPosition = _parameterList[parmIndex];
            if (paramDataPosition != null && paramDataPosition.IsFloat() && paramDataPosition._floatValues.Length > 0)
            {
                paramDataPosition._floatValues[0] = pointPosition;
            }
            else
            {
                bResult = false;
            }

            HEU_ParameterData paramDataValue = _parameterList[parmIndex + 1];
            if (paramDataValue != null && paramDataValue.IsFloat() && paramDataValue._floatValues.Length > 0)
            {
                paramDataValue._floatValues[0] = pointValue;
            }
            else
            {
                bResult = false;
            }

            HEU_ParameterData paramDataInterpolationType = _parameterList[parmIndex + 2];
            if (paramDataInterpolationType != null && paramDataInterpolationType._intValues.Length > 0)
            {
                paramDataInterpolationType._intValues[0] = (int)interpolationType;
            }
            else
            {
                bResult = false;
            }


            if (!bResult)
            {
                HEU_Logger.LogWarningFormat("{0}: subparameters are not found.", parameterName);
                return false;
            }

            if (bRecookAsset) Recook();

            return true;
        }

        /// <inheritdoc />
        public bool GetFloatRampParameterPointValue(
            string parameterName,
            int pointIndex,
            out float pointPosition,
            out float pointValue,
            out HEU_HoudiniRampInterpolationTypeWrapper interpolationType
        )
        {
            pointPosition = 0;
            pointValue = 0;
            interpolationType = HEU_HoudiniRampInterpolationTypeWrapper.CONSTANT;

            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsFloatRamp())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (paramData._childParameterIDs == null || paramData._childParameterIDs.Count < 3)
            {
                HEU_Logger.LogWarningFormat("{0}: subparameters are not found.", parameterName);
                return false;
            }

            // Return true if we can set all of them
            bool bResult = true;

            // For ramps, the number of instances is the number of points in the ramp
            // Each point can then have a number of parameters.
            int numPoints = paramData._parmInfo.instanceCount;
            int numParamsPerPoint = paramData._parmInfo.instanceLength;
            int pointID = pointIndex * numParamsPerPoint;

            if (pointID >= paramData._childParameterIDs.Count)
            {
                HEU_Logger.LogWarningFormat("{0}: subparameters are not found.", parameterName);
                return false;
            }

            int parmIndex = paramData._childParameterIDs[pointID];
            if (parmIndex + 2 >= _parameterList.Count)
            {
                HEU_Logger.LogWarningFormat("{0}: subparameters are not found.", parameterName);
                return false;
            }

            HEU_ParameterData paramDataPosition = _parameterList[parmIndex];
            if (paramDataPosition != null && paramDataPosition.IsFloat() && paramDataPosition._floatValues.Length > 0)
            {
                pointPosition = paramDataPosition._floatValues[0];
            }
            else
            {
                bResult = false;
            }

            HEU_ParameterData paramDataValue = _parameterList[parmIndex + 1];
            if (paramDataValue != null && paramDataValue.IsFloat() && paramDataValue._floatValues.Length > 0)
            {
                pointValue = paramDataValue._floatValues[0];
            }
            else
            {
                bResult = false;
            }

            HEU_ParameterData paramDataInterpolationType = _parameterList[parmIndex + 2];
            if (paramDataInterpolationType != null && paramDataInterpolationType._intValues.Length > 0)
            {
                interpolationType = (HEU_HoudiniRampInterpolationTypeWrapper)paramDataInterpolationType._intValues[0];
            }
            else
            {
                bResult = false;
            }

            if (!bResult)
            {
                HEU_Logger.LogWarningFormat("{0}: subparameters are not found.", parameterName);
                return false;
            }

            return true;
        }

        /// <inheritdoc />
        public bool SetFloatRampParameterPoints(
            string parameterName,
            HEU_FloatRampPointWrapper[] rampPoints,
            bool bRecookAsset = false
        )
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsFloatRamp())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            bool bResult = true;

            for (int i = 0; i < rampPoints.Length; i++)
            {
                bResult &= SetFloatRampParameterPointValue(parameterName, i, rampPoints[i].Position, rampPoints[i].Value, rampPoints[i].Interpolation,
                    false);
            }

            if (bRecookAsset) Recook();

            return true;
        }

        /// <inheritdoc />
        public bool GetFloatRampParameterPoints(
            string parameterName,
            out HEU_FloatRampPointWrapper[] rampPoints
        )
        {
            rampPoints = null;

            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsFloatRamp())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            int numPoints = paramData._parmInfo.instanceCount;
            rampPoints = new HEU_FloatRampPointWrapper[numPoints];

            bool bResult = true;

            for (int i = 0; i < numPoints; i++)
            {
                float pointPosition;
                float pointValue;
                HEU_HoudiniRampInterpolationTypeWrapper interpolationType = HEU_HoudiniRampInterpolationTypeWrapper.LINEAR;

                bResult &= GetFloatRampParameterPointValue(parameterName, i, out pointPosition, out pointValue, out interpolationType);

                rampPoints[i] = new HEU_FloatRampPointWrapper(pointPosition, pointValue, interpolationType);
            }

            return true;
        }

        /// <inheritdoc />
        public bool SetColorRampParameterPointValue(
            string parameterName,
            int pointIndex,
            float pointPosition,
            Color pointValue,
            HEU_HoudiniRampInterpolationTypeWrapper interpolationType = HEU_HoudiniRampInterpolationTypeWrapper.LINEAR,
            bool bRecookAsset = false
        )
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsColorRamp())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (paramData._childParameterIDs == null || paramData._childParameterIDs.Count < 3)
            {
                HEU_Logger.LogWarningFormat("{0}: subparameters are not found.", parameterName);
                return false;
            }

            // Return true if we can set all of them
            bool bResult = true;

            // For ramps, the number of instances is the number of points in the ramp
            // Each point can then have a number of parameters.
            int numPoints = paramData._parmInfo.instanceCount;
            int numParamsPerPoint = paramData._parmInfo.instanceLength;
            int pointID = pointIndex * numParamsPerPoint;

            if (pointID >= paramData._childParameterIDs.Count)
            {
                HEU_Logger.LogWarningFormat("{0}: subparameters are not found.", parameterName);
                return false;
            }

            int parmIndex = paramData._childParameterIDs[pointID];
            if (parmIndex + 2 >= _parameterList.Count)
            {
                HEU_Logger.LogWarningFormat("{0}: subparameters are not found.", parameterName);
                return false;
            }

            HEU_ParameterData paramDataPosition = _parameterList[parmIndex];
            if (paramDataPosition != null && paramDataPosition.IsFloat() && paramDataPosition._floatValues.Length > 0)
            {
                paramDataPosition._floatValues[0] = pointPosition;
            }
            else
            {
                bResult = false;
            }


            HEU_ParameterData paramDataValue = _parameterList[parmIndex + 1];
            if (paramDataValue != null && paramDataValue.IsColor())
            {
                paramDataValue._color = pointValue;
            }
            else
            {
                bResult = false;
            }

            HEU_ParameterData paramDataInterpolationType = _parameterList[parmIndex + 2];
            if (paramDataInterpolationType != null && paramDataInterpolationType._intValues.Length > 0)
            {
                paramDataInterpolationType._intValues[0] = (int)interpolationType;
            }
            else
            {
                bResult = false;
            }

            if (!bResult)
            {
                HEU_Logger.LogWarningFormat("{0}: subparameters are not found.", parameterName);
                return false;
            }

            if (bRecookAsset) Recook();

            return true;
        }

        /// <inheritdoc />
        public bool GetColorRampParameterPointValue(
            string parameterName,
            int pointIndex,
            out float pointPosition,
            out Color pointValue,
            out HEU_HoudiniRampInterpolationTypeWrapper interpolationType
        )
        {
            pointPosition = 0;
            pointValue = Color.black;
            interpolationType = HEU_HoudiniRampInterpolationTypeWrapper.CONSTANT;

            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsColorRamp())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (paramData._childParameterIDs == null || paramData._childParameterIDs.Count < 3)
            {
                HEU_Logger.LogWarningFormat("{0}: subparameters are not found.", parameterName);
                return false;
            }

            // Return true if we can set all of them
            bool bResult = true;

            // For ramps, the number of instances is the number of points in the ramp
            // Each point can then have a number of parameters.
            int numPoints = paramData._parmInfo.instanceCount;
            int numParamsPerPoint = paramData._parmInfo.instanceLength;
            int pointID = pointIndex * numParamsPerPoint;

            if (pointID >= paramData._childParameterIDs.Count)
            {
                HEU_Logger.LogWarningFormat("{0}: subparameters are not found.", parameterName);
                return false;
            }

            int parmIndex = paramData._childParameterIDs[pointID];
            if (parmIndex + 2 >= _parameterList.Count)
            {
                HEU_Logger.LogWarningFormat("{0}: subparameters are not found.", parameterName);
                return false;
            }

            HEU_ParameterData paramDataPosition = _parameterList[parmIndex];
            if (paramDataPosition != null && paramDataPosition.IsFloat() && paramDataPosition._floatValues.Length > 0)
            {
                pointPosition = paramDataPosition._floatValues[0];
            }
            else
            {
                bResult = false;
            }

            HEU_ParameterData paramDataValue = _parameterList[parmIndex + 1];
            if (paramDataValue != null && paramDataValue.IsColor())
            {
                pointValue = paramDataValue._color;
            }
            else
            {
                bResult = false;
            }

            HEU_ParameterData paramDataInterpolationType = _parameterList[parmIndex + 2];
            if (paramDataInterpolationType != null && paramDataInterpolationType._intValues.Length > 0)
            {
                interpolationType = (HEU_HoudiniRampInterpolationTypeWrapper)paramDataInterpolationType._intValues[0];
            }
            else
            {
                bResult = false;
            }

            if (!bResult)
            {
                HEU_Logger.LogWarningFormat("{0}: subparameters are not found.", parameterName);
                return false;
            }

            return true;
        }

        /// <inheritdoc />
        public bool SetColorRampParameterPoints(
            string parameterName,
            HEU_ColorRampPointWrapper[] rampPoints,
            bool bRecookAsset = false
        )
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsColorRamp())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            bool bResult = true;

            for (int i = 0; i < rampPoints.Length; i++)
            {
                bResult &= SetColorRampParameterPointValue(parameterName, i, rampPoints[i].Position, rampPoints[i].Value, rampPoints[i].Interpolation,
                    false);
            }

            if (bRecookAsset) Recook();

            return true;
        }

        /// <inheritdoc />
        public bool GetColorRampParameterPoints(
            string parameterName,
            out HEU_ColorRampPointWrapper[] rampPoints
        )
        {
            rampPoints = null;

            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsColorRamp())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            int numPoints = paramData._parmInfo.instanceCount;
            rampPoints = new HEU_ColorRampPointWrapper[numPoints];

            bool bResult = true;

            for (int i = 0; i < numPoints; i++)
            {
                float pointPosition;
                Color pointValue;
                HEU_HoudiniRampInterpolationTypeWrapper interpolationType = HEU_HoudiniRampInterpolationTypeWrapper.LINEAR;

                bResult &= GetColorRampParameterPointValue(parameterName, i, out pointPosition, out pointValue, out interpolationType);

                rampPoints[i] = new HEU_ColorRampPointWrapper(pointPosition, pointValue, interpolationType);
            }

            return true;
        }

        /// <inheritdoc />
        public bool TriggerButtonParameter(string parameterName)
        {
            HEU_ParameterData paramData = GetParameter(parameterName);
            if (paramData == null)
            {
                HEU_Logger.LogWarningFormat("{0}: is not found.", parameterName);
                return false;
            }

            if (!paramData.IsButton())
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            if (paramData._intValues == null || paramData._intValues.Length == 0)
            {
                HEU_Logger.LogWarningFormat("{0}: is not the correct type!.", parameterName);
                return false;
            }

            paramData._intValues[0] = paramData._intValues[0] == 0 ? 1 : 0;
            Recook();

            return true;
        }

        /// <inheritdoc />
        public bool SetParameterTuples(
            Dictionary<string, HEU_ParameterTupleWrapper> parameterTuples,
            bool bRecook = true
        )
        {
            foreach (KeyValuePair<string, HEU_ParameterTupleWrapper> tuple in parameterTuples)
            {
                string name = tuple.Key;
                HEU_ParameterTupleWrapper parameterTuple = tuple.Value;

                HEU_ParameterData parameterData = GetParameter(name);
                if (parameterTuple == null || parameterData == null)
                {
                    HEU_Logger.LogWarningFormat("{0}: is not found.", name);
                    return false;
                }

                bool bResult = true;

                if (parameterTuple._boolValues != null && parameterTuple._boolValues.Length > 0)
                {
                    int tupleSize = parameterTuple._boolValues.Length;
                    for (int i = 0; i < tupleSize; i++)
                    {
                        bResult &= SetBoolParameterValue(name, parameterTuple._boolValues[i], i);
                    }
                }

                if (parameterTuple._intValues != null && parameterTuple._intValues.Length > 0)
                {
                    int tupleSize = parameterTuple._intValues.Length;
                    for (int i = 0; i < tupleSize; i++)
                    {
                        bResult &= SetIntParameterValue(name, parameterTuple._intValues[i], i);
                    }
                }

                if (parameterTuple._floatValues != null && parameterTuple._floatValues.Length > 0)
                {
                    int tupleSize = parameterTuple._floatValues.Length;
                    for (int i = 0; i < tupleSize; i++)
                    {
                        bResult &= SetFloatParameterValue(name, parameterTuple._floatValues[i], i);
                    }
                }

                if (parameterTuple._stringValues != null && parameterTuple._stringValues.Length > 0)
                {
                    int tupleSize = parameterTuple._stringValues.Length;
                    for (int i = 0; i < tupleSize; i++)
                    {
                        bResult &= SetStringParameterValue(name, parameterTuple._stringValues[i], i);
                    }
                }

                if (!bResult)
                {
                    HEU_Logger.LogWarningFormat("{0}: failed to set parameter!", name);
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public bool GetParameterTuples(out Dictionary<string, HEU_ParameterTupleWrapper> parameterTuples)
        {
            parameterTuples = new Dictionary<string, HEU_ParameterTupleWrapper>();
            List<HEU_ParameterData> parameters = GetParameters();
            int numParameters = parameters.Count;

            for (int i = 0; i < numParameters; i++)
            {
                HEU_ParameterData parameter = parameters[i];
                int tupleSize = parameter._parmInfo.size;
                string name = parameter._name;
                HEU_ParameterTupleWrapper parameterTuple = new HEU_ParameterTupleWrapper();
                bool bSkipped = false;

                switch (parameter._parmInfo.type)
                {
                    case HAPI_ParmType.HAPI_PARMTYPE_INT:
                    case HAPI_ParmType.HAPI_PARMTYPE_MULTIPARMLIST:
                        // A float/color ramp is a multiparm list.
                        if (parameter.IsColorRamp())
                        {
                            GetColorRampParameterPoints(name, out parameterTuple._colorRampValues);
                        }
                        else if (parameter.IsFloatRamp())
                        {
                            GetFloatRampParameterPoints(name, out parameterTuple._floatRampValues);
                        }
                        else
                        {
                            // Regular int
                            parameterTuple._intValues = new int[tupleSize];
                            for (int j = 0; j < tupleSize; j++)
                            {
                                GetIntParameterValue(name, out parameterTuple._intValues[j], j);
                            }
                        }

                        break;

                    case HAPI_ParmType.HAPI_PARMTYPE_TOGGLE:
                        parameterTuple._boolValues = new bool[tupleSize];
                        for (int j = 0; j < tupleSize; j++)
                        {
                            GetBoolParameterValue(name, out parameterTuple._boolValues[j]);
                        }

                        break;
                    case HAPI_ParmType.HAPI_PARMTYPE_FLOAT:
                    case HAPI_ParmType.HAPI_PARMTYPE_COLOR:
                        parameterTuple._floatValues = new float[tupleSize];
                        for (int j = 0; j < tupleSize; j++)
                        {
                            GetFloatParameterValue(name, out parameterTuple._floatValues[j], j);
                        }

                        break;

                    case HAPI_ParmType.HAPI_PARMTYPE_STRING:
                    case HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE:
                    case HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_GEO:
                    case HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_IMAGE:
                    case HAPI_ParmType.HAPI_PARMTYPE_NODE:
                    case HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_DIR:
                        parameterTuple.StringValues = new string[tupleSize];
                        for (int j = 0; j < tupleSize; j++)
                        {
                            GetStringParameterValue(name, out parameterTuple.StringValues[j], j);
                        }

                        break;
                    case HAPI_ParmType.HAPI_PARMTYPE_BUTTON:
                    case HAPI_ParmType.HAPI_PARMTYPE_FOLDER:
                    case HAPI_ParmType.HAPI_PARMTYPE_LABEL:
                    case HAPI_ParmType.HAPI_PARMTYPE_SEPARATOR:
                        bSkipped = true;
                        break;
                    default:
                        bSkipped = true;
                        break;
                }

                if (!bSkipped)
                {
                    parameterTuples.Add(name, parameterTuple);
                }
            }

            return true;
        }

        // ================================================================================================================


        //	LOGIC -----------------------------------------------------------------------------------------------------
        internal bool Initialize(HEU_SessionBase session, HAPI_NodeId nodeID, ref HAPI_NodeInfo nodeInfo,
            Dictionary<string, HEU_ParameterData> previousParamFolders, Dictionary<string, HEU_InputNode> previousParamInputNodes,
            HEU_HoudiniAsset parentAsset)
        {
            _nodeID = nodeID;
            _parentAsset = parentAsset;

            HAPI_ParmInfo[] parmInfos = new HAPI_ParmInfo[nodeInfo.parmCount];
            if (!HEU_GeneralUtility.GetArray1Arg(nodeID, session.GetParams, parmInfos, 0, nodeInfo.parmCount))
            {
                return false;
            }

            _rootParameters = new List<int>();
            _parameterList = new List<HEU_ParameterData>();
            Dictionary<HAPI_NodeId, HEU_ParameterData> parameterMap = new Dictionary<HAPI_NodeId, HEU_ParameterData>();

            // Load in all the parameter values.

            _paramInts = new int[nodeInfo.parmIntValueCount];
            if (!HEU_GeneralUtility.GetArray1Arg(nodeID, session.GetParamIntValues, _paramInts, 0, nodeInfo.parmIntValueCount))
            {
                return false;
            }

            _paramFloats = new float[nodeInfo.parmFloatValueCount];
            if (!HEU_GeneralUtility.GetArray1Arg(nodeID, session.GetParamFloatValues, _paramFloats, 0, nodeInfo.parmFloatValueCount))
            {
                return false;
            }

            HAPI_StringHandle[] parmStringHandles = new HAPI_StringHandle[nodeInfo.parmStringValueCount];
            if (!HEU_GeneralUtility.GetArray1Arg(nodeID, session.GetParamStringValues, parmStringHandles, 0, nodeInfo.parmStringValueCount))
            {
                return false;
            }

            // Convert to actual strings
            _paramStrings = new string[nodeInfo.parmStringValueCount];
            for (int s = 0; s < nodeInfo.parmStringValueCount; ++s)
            {
                _paramStrings[s] = HEU_SessionManager.GetString(parmStringHandles[s], session);
            }

            _paramChoices = new HAPI_ParmChoiceInfo[nodeInfo.parmChoiceCount];
            if (!HEU_GeneralUtility.GetArray1Arg(nodeID, session.GetParamChoiceValues, _paramChoices, 0, nodeInfo.parmChoiceCount))
            {
                return false;
            }

            // Store ramps temporarily to post-process them later
            List<HEU_ParameterData> rampParameters = new List<HEU_ParameterData>();

            Stack<HEU_ParameterData> folderListParameters = new Stack<HEU_ParameterData>();
            HEU_ParameterData currentFolderList = null;

            // Parse each param info and build up the local representation of the hierarchy.
            // Note that this assumes that parmInfos is ordered as specified in the docs.
            // Specifically, a child parameter will always be listed after the containing parent's folder.
            for (int i = 0; i < nodeInfo.parmCount; ++i)
            {
                HAPI_ParmInfo parmInfo = parmInfos[i];

                if (currentFolderList != null)
                {
                    // We're in a folder list. Check if all its children have been processed. If not, increment children processed.

                    while (currentFolderList._folderListChildrenProcessed >= currentFolderList._parmInfo.size)
                    {
                        // Already processed all folders in folder list, so move to previous folder list or nullify if none left
                        if (folderListParameters.Count > 0)
                        {
                            currentFolderList = folderListParameters.Pop();
                        }
                        else
                        {
                            currentFolderList = null;
                            break;
                        }
                    }

                    if (currentFolderList != null)
                    {
                        // This is part of a folder list, so mark as processed
                        currentFolderList._folderListChildrenProcessed++;
                        //HEU_Logger.LogFormat("Updating folder list children to {0} for {1}", currentFolderList._folderListChildrenProcessed, currentFolderList._name);

                        // Sanity check because folders must come right after the folder list
                        if (parmInfo.type != HAPI_ParmType.HAPI_PARMTYPE_FOLDER)
                        {
                            HEU_Logger.LogErrorFormat("Expected {0} type but got {1} for parameter {2}", HAPI_ParmType.HAPI_PARMTYPE_FOLDER,
                                parmInfo.type, HEU_SessionManager.GetString(parmInfo.nameSH, session));
                        }
                    }
                }

                if (parmInfo.id < 0 || parmInfo.childIndex < 0)
                {
                    HEU_Logger.LogWarningFormat("Corrupt parameter detected with name {0}. Skipping it.",
                        HEU_SessionManager.GetString(parmInfo.nameSH, session));
                    continue;
                }

                //HEU_Logger.LogFormat("Param: name={0}, type={1}, size={2}, invisible={3}, parentID={4}, instanceNum={5}, childIndex={6}", 
                //	HEU_SessionManager.GetString(parmInfo.nameSH, session), parmInfo.type, parmInfo.size, parmInfo.invisible, parmInfo.parentId,
                //	parmInfo.instanceNum, parmInfo.childIndex);

                if (parmInfo.invisible)
                {
                    continue;
                }

                // Skip this param if any of the parm's parent folders are invisible
                bool bSkipParam = false;
                HAPI_ParmId parentID = parmInfo.parentId;
                while (parentID > 0 && !bSkipParam)
                {
                    int parentIndex = Array.FindIndex(parmInfos, p => p.id == parentID);
                    if (parentIndex >= 0)
                    {
                        if (parmInfos[parentIndex].invisible &&
                            (parmInfos[parentIndex].type == HAPI_ParmType.HAPI_PARMTYPE_FOLDER
                             || parmInfos[parentIndex].type == HAPI_ParmType.HAPI_PARMTYPE_FOLDERLIST))
                        {
                            bSkipParam = true;
                        }

                        parentID = parmInfos[parentIndex].parentId;
                    }
                    else
                    {
                        HEU_Logger.LogErrorFormat("Parent of parameter {0} not found!", parmInfo.id);
                        bSkipParam = true;
                    }
                }

                if (bSkipParam)
                {
                    continue;
                }

                HEU_ParameterData newParameter = new HEU_ParameterData();

                if (parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_FOLDERLIST)
                {
                    // For folder list, push the current container folder list in stack, and set the new one as current.
                    if (currentFolderList != null)
                    {
                        folderListParameters.Push(currentFolderList);
                    }

                    currentFolderList = newParameter;
                }
                else if (parmInfo.type >= HAPI_ParmType.HAPI_PARMTYPE_CONTAINER_START && parmInfo.type <= HAPI_ParmType.HAPI_PARMTYPE_CONTAINER_END)
                {
                    // Contains list of folders.
                    // Do nothing for containers. We're just going to use the Folder to get the children (see next case).
                    continue;
                }
                else if (parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_FOLDER || parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_MULTIPARMLIST)
                {
                    // Contains other containers or regular parms. Handling below.
                }
                else
                {
                    // Regular params (not a container). Handling below.
                }

                if (newParameter != null)
                {
                    // Initialize with parm info
                    newParameter._parmInfo = parmInfo;
                    newParameter._name = HEU_SessionManager.GetString(parmInfo.nameSH, session);
                    newParameter._labelName = HEU_SessionManager.GetString(parmInfo.labelSH, session);
                    newParameter._help = HEU_SessionManager.GetString(parmInfo.helpSH, session);

                    // Set its value based on type
                    switch (parmInfo.type)
                    {
                        case HAPI_ParmType.HAPI_PARMTYPE_INT:
                        {
                            newParameter._intValues = new int[parmInfo.size];
                            Array.Copy(_paramInts, parmInfo.intValuesIndex, newParameter._intValues, 0, parmInfo.size);

                            if (parmInfo.choiceCount > 0 && parmInfo.scriptType != HAPI_PrmScriptType.HAPI_PRM_SCRIPT_TYPE_BUTTONSTRIP)
                            {
                                // Choice list for Int

                                // We need to add the user labels and their corresponding int values
                                newParameter._choiceLabels = new GUIContent[parmInfo.choiceCount];

                                // This is the list of values that Unity Inspector requires for dropdowns
                                newParameter._choiceIntValues = new int[parmInfo.choiceCount];
                                HAPI_ChoiceListType choiceType = parmInfo.choiceListType;

                                for (int c = 0; c < parmInfo.choiceCount; ++c)
                                {
                                    // Store the user friendly labels for each choice
                                    string labelStr = HEU_SessionManager.GetString(_paramChoices[parmInfo.choiceIndex + c].labelSH, session);
                                    newParameter._choiceLabels[c] = new GUIContent(labelStr);

                                    string tokenStr = HEU_SessionManager.GetString(_paramChoices[parmInfo.choiceIndex + c].valueSH, session);

                                    // This will be the index of the above string value for Unity
                                    newParameter._choiceIntValues[c] = c;

                                    if (parmInfo.useMenuItemTokenAsValue)
                                    {
                                        try
                                        {
                                            int value = Int32.Parse(tokenStr);
                                            newParameter._choiceIntValues[c] = value;
                                        }
                                        catch (Exception e)
                                        {
                                            HEU_Logger.LogWarningFormat("UseMenuItemTokenAsValue set but unable to parse token value: {0}",
                                                e.ToString());
                                        }
                                    }

                                    // Store the current chosen value's index. This is to let Unity know which option to display.
                                    if (_paramInts[parmInfo.intValuesIndex] == newParameter._choiceIntValues[c])
                                    {
                                        newParameter._choiceValue = newParameter._choiceIntValues[c];
                                    }
                                }
                            }
                            else if (parmInfo.choiceCount > 0 && parmInfo.scriptType == HAPI_PrmScriptType.HAPI_PRM_SCRIPT_TYPE_BUTTONSTRIP)
                            {
                                newParameter._choiceLabels = new GUIContent[parmInfo.choiceCount];

                                for (int c = 0; c < parmInfo.choiceCount; ++c)
                                {
                                    // Store the user friendly labels for each choice
                                    string labelStr = HEU_SessionManager.GetString(_paramChoices[parmInfo.choiceIndex + c].labelSH, session);
                                    newParameter._choiceLabels[c] = new GUIContent(labelStr);
                                }
                            }

                            break;
                        }
                        case HAPI_ParmType.HAPI_PARMTYPE_FLOAT:
                        {
                            //HEU_Logger.LogFormat("Param: name:{0}, size:{1}", parmInfo.label, parmInfo.size);

                            newParameter._floatValues = new float[parmInfo.size];
                            Array.Copy(_paramFloats, parmInfo.floatValuesIndex, newParameter._floatValues, 0, parmInfo.size);

                            //HEU_Logger.LogFormat("Param float with name {0}. Value = {1}", newParameter._name, newParameter._floatValues[parmInfo.size - 1]);

                            break;
                        }
                        case HAPI_ParmType.HAPI_PARMTYPE_STRING:
                        {
                            newParameter._stringValues = new string[parmInfo.size];
                            Array.Copy(_paramStrings, parmInfo.stringValuesIndex, newParameter._stringValues, 0, parmInfo.size);

                            if (parmInfo.tagCount > 0)
                            {
                                bool bHasPathTag = false;
                                if (session.ParmHasTag(nodeID, parmInfo.id, "heuassetpath", ref bHasPathTag))
                                {
                                    newParameter._hasAssetPathTag = bHasPathTag;
                                }
                            }

                            if (parmInfo.choiceCount > 0)
                            {
                                // Choice list

                                // We need to add the user labels and their corresponding string values
                                newParameter._choiceLabels = new GUIContent[parmInfo.choiceCount];
                                // This is the list of values Houdini requires
                                newParameter._choiceStringValues = new string[parmInfo.choiceCount];

                                // This is the list of values that Unity Inspector requires.
                                // The Inspector requires an int array so we give it one.
                                newParameter._choiceIntValues = new int[parmInfo.choiceCount];

                                for (int c = 0; c < parmInfo.choiceCount; ++c)
                                {
                                    // Store the user friendly labels for each choice
                                    string labelStr = HEU_SessionManager.GetString(_paramChoices[parmInfo.choiceIndex + c].labelSH, session);
                                    newParameter._choiceLabels[c] = new GUIContent(labelStr);

                                    // Store the string value that Houdini requires
                                    newParameter._choiceStringValues[c] =
                                        HEU_SessionManager.GetString(_paramChoices[parmInfo.choiceIndex + c].valueSH, session);

                                    // This will be the index of the above string value
                                    newParameter._choiceIntValues[c] = c;

                                    // Store the current chosen value
                                    // We look up our list of stringValues, and set the index into _choiceStringValues where
                                    // the string values match.
                                    if (_paramStrings[parmInfo.stringValuesIndex] == newParameter._choiceStringValues[c])
                                    {
                                        newParameter._choiceValue = newParameter._choiceIntValues[c];
                                    }
                                }
                            }

                            break;
                        }
                        case HAPI_ParmType.HAPI_PARMTYPE_TOGGLE:
                        {
                            newParameter._toggle = Convert.ToBoolean(_paramInts[parmInfo.intValuesIndex]);

                            break;
                        }
                        case HAPI_ParmType.HAPI_PARMTYPE_COLOR:
                        {
                            if (parmInfo.size == 3)
                            {
                                newParameter._color = new Color(_paramFloats[parmInfo.floatValuesIndex], _paramFloats[parmInfo.floatValuesIndex + 1],
                                    _paramFloats[parmInfo.floatValuesIndex + 2], 1f);
                            }
                            else if (parmInfo.size == 4)
                            {
                                newParameter._color = new Color(_paramFloats[parmInfo.floatValuesIndex], _paramFloats[parmInfo.floatValuesIndex + 1],
                                    _paramFloats[parmInfo.floatValuesIndex + 2], _paramFloats[parmInfo.floatValuesIndex + 3]);
                            }
                            else
                            {
                                HEU_Logger.LogWarningFormat("Unsupported color parameter with label {0} and size {1}.",
                                    HEU_SessionManager.GetString(parmInfo.labelSH, session), parmInfo.size);
                            }

                            break;
                        }
                        case HAPI_ParmType.HAPI_PARMTYPE_FOLDER:
                        case HAPI_ParmType.HAPI_PARMTYPE_FOLDERLIST:
                        case HAPI_ParmType.HAPI_PARMTYPE_FOLDERLIST_RADIO:
                        {
                            // Sync up the show/hide and tab index states
                            if (previousParamFolders != null)
                            {
                                HEU_ParameterData oldFolderParameterData = null;
                                if (previousParamFolders.TryGetValue(newParameter._name, out oldFolderParameterData))
                                {
                                    newParameter._showChildren = oldFolderParameterData._showChildren;
                                    newParameter._tabSelectedIndex = oldFolderParameterData._tabSelectedIndex;
                                }
                            }

                            break;
                        }
                        case HAPI_ParmType.HAPI_PARMTYPE_MULTIPARMLIST:
                        {
                            // For multiparms, we treat them pretty similar to folder lists.
                            // The difference is that the instances can be changed. This is handled in the UI drawing.

                            // parmInfo.instanceLength - # of parameters per instance
                            // parmInfo.instanceCount - total # of instances
                            // parmInfo.instanceStartOffset - instance numbers' start
                            // parmInfo.isChildOfMultiParm - flags whether this instance is a child of a multiparm (parent)
                            // parmInfo.instanceNum - instance this child belongs to

                            // Note: adding / removing multiparm instance requires a complete rebuild of parameters, and UI refresh

                            //HEU_Logger.LogFormat("MultiParm: id: {5}, # param per instance: {0}, # instances: {1}, start offset: {2}, childOfMutli: {3}, instanceNum: {4}",
                            //	parmInfo.instanceLength, parmInfo.instanceCount, parmInfo.instanceStartOffset, parmInfo.isChildOfMultiParm, parmInfo.instanceNum,
                            //	HEU_SessionManager.GetString(parmInfo.nameSH, session));

                            if (parmInfo.rampType > HAPI_RampType.HAPI_RAMPTYPE_INVALID && parmInfo.rampType < HAPI_RampType.HAPI_RAMPTYPE_MAX)
                            {
                                rampParameters.Add(newParameter);
                            }

                            break;
                        }
                        case HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE:
                        case HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_DIR:
                        case HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_GEO:
                        case HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_IMAGE:
                        {
                            newParameter._stringValues = new string[parmInfo.size];
                            Array.Copy(_paramStrings, parmInfo.stringValuesIndex, newParameter._stringValues, 0, parmInfo.size);

                            // Cache the file type
                            newParameter._fileTypeInfo = HEU_SessionManager.GetString(parmInfo.typeInfoSH, session);

                            break;
                        }
                        case HAPI_ParmType.HAPI_PARMTYPE_BUTTON:
                        {
                            newParameter._intValues = new int[parmInfo.size];
                            Array.Copy(_paramInts, parmInfo.intValuesIndex, newParameter._intValues, 0, parmInfo.size);
                            break;
                        }
                        case HAPI_ParmType.HAPI_PARMTYPE_SEPARATOR:
                        {
                            break;
                        }
                        case HAPI_ParmType.HAPI_PARMTYPE_LABEL:
                        {
                            // No need to do anything
                            newParameter._stringValues = new string[parmInfo.size];
                            Array.Copy(_paramStrings, parmInfo.stringValuesIndex, newParameter._stringValues, 0, parmInfo.size);

                            break;
                        }
                        case HAPI_ParmType.HAPI_PARMTYPE_NODE:
                        {
                            if (previousParamInputNodes != null)
                            {
                                HEU_InputNode foundInputNode = null;
                                previousParamInputNodes.TryGetValue(newParameter._name, out foundInputNode);

                                if (foundInputNode != null)
                                {
                                    // It should be okay to set the saved input node data as long as its valid, regardless of whether
                                    // it matches Houdini session. The idea being that the user's saved state is more accurate than
                                    // whats in the Houdini session, though the session should take the correct value on recook.
                                    newParameter._paramInputNode = foundInputNode;

                                    // Input node might have been removed from parent asset when cleaning parameters,
                                    // so add it back in
                                    parentAsset.AddInputNode(foundInputNode);
                                }
                            }

                            if (newParameter._paramInputNode == null)
                            {
                                newParameter._paramInputNode = HEU_InputNode.CreateSetupInput(parentAsset.AssetInfo.nodeId, 0, newParameter._name,
                                    newParameter._labelName, HEU_InputNode.InputNodeType.PARAMETER, parentAsset);
                                if (newParameter._paramInputNode != null)
                                {
                                    newParameter._paramInputNode._paramName = newParameter._name;
                                    parentAsset.AddInputNode(newParameter._paramInputNode);
                                }
                            }

                            break;
                        }
                        default:
                        {
                            HEU_Logger.Log("Unsupported parameter type: " + parmInfo.type);
                            break;
                        }
                    }

                    // Add to serializable map
                    parameterMap.Add(newParameter.ParmID, newParameter);

                    int listIndex = _parameterList.Count;
                    newParameter._unityIndex = listIndex;
                    _parameterList.Add(newParameter);

                    // Now add to parent list

                    if (currentFolderList != null && newParameter._parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_FOLDER)
                    {
                        // Folder is part of a folder list, in which case we add to the folder list as its child
                        currentFolderList._childParameterIDs.Add(listIndex);
                        //HEU_Logger.LogFormat("Adding child param {0} to folder list {1}", newParameter._name, currentFolderList._name);
                    }
                    else if (newParameter.ParentID == HEU_Defines.HEU_INVALID_NODE_ID)
                    {
                        // No parent: store the root level parm in list.
                        _rootParameters.Add(listIndex);
                    }
                    else
                    {
                        // For mutliparams, the ParentID will be valid so we will add to its parent multiparm container

                        // Look up parent and add to it
                        //HEU_Logger.LogFormat("Child with Parent: name={0}, instance num={1}", HEU_SessionManager.GetString(parmInfo.nameSH, session), parmInfo.instanceNum);
                        HEU_ParameterData parentParameter = null;
                        if (parameterMap.TryGetValue(newParameter.ParentID, out parentParameter))
                        {
                            // Store the list index of the current parameter into its parent's child list
                            //HEU_Logger.LogFormat("Found parent id: {0}", HEU_SessionManager.GetString(parentParameter._parmInfo.nameSH, session));

                            bool bInserted = false;
                            int numChildren = parentParameter._childParameterIDs.Count;
                            if (parmInfo.isChildOfMultiParm && numChildren > 0)
                            {
                                // For multiparms, keep the list ordered based on instance number.
                                // The ordered list allows us to draw Inspector UI quickly.
                                for (int j = 0; j < numChildren; ++j)
                                {
                                    HEU_ParameterData childParm = GetParameter(parentParameter._childParameterIDs[j]);
                                    if (childParm._parmInfo.instanceNum >= 0 && parmInfo.instanceNum < childParm._parmInfo.instanceNum)
                                    {
                                        parentParameter._childParameterIDs.Insert(j, listIndex);
                                        bInserted = true;
                                        break;
                                    }
                                }
                            }

                            if (!bInserted)
                            {
                                parentParameter._childParameterIDs.Add(listIndex);
                                //HEU_Logger.LogFormat("Added child {0} to parent {1} with instance num {2} at index {3}",
                                //	HEU_SessionManager.GetString(newParameter._parmInfo.nameSH, session),
                                //	HEU_SessionManager.GetString(parentParameter._parmInfo.nameSH, session),
                                //	newParameter._parmInfo.instanceNum, parentParameter._childParameterIDs.Count - 1);
                            }
                        }
                        else
                        {
                            HEU_Logger.LogErrorFormat("Unable to find parent parameter with id {0}. It should have already been added to list!\n"
                                                      + "Parameter with id {0} and name {1} will not be showing up on UI.", newParameter.ParmID,
                                newParameter._name);
                            continue;
                        }
                    }
                }
            }

            // Setup each ramp parameter for quicker drawing
            foreach (HEU_ParameterData ramp in rampParameters)
            {
                SetupRampParameter(ramp);
            }

            //HEU_Logger.Log("Param regenerated!");
            _recacheUI = true;

            _validParameters = true;
            return true;
        }

        // Use parent IDs, not the suspect child list. This also excludes orphaned
        // rows missing from the list without excluding unrelated parameters.
        private HashSet<int> InvalidRampIDs(bool report)
        {
            HashSet<int> invalid = null;
            foreach (HEU_ParameterData ramp in _parameterList)
            {
                if (!ramp.IsRamp() || HasValidRampLayout(ramp)) continue;
                if (invalid == null) invalid = new HashSet<int>();
                invalid.Add(ramp.ParmID);
                if (report)
                    HEU_Logger.LogWarningFormat("Skipping incomplete ramp {0} ({1}) for this upload.", ramp._labelName, ramp._name);
            }
            return invalid;
        }

        // Both the graph builder and the Inspector consume position/value/mode triples.
        // Validate Houdini rows, not the Unity key count, which can change during editing.
        internal bool HasValidRampLayout(HEU_ParameterData ramp)
        {
            int count = ramp._parmInfo.instanceCount;
            List<int> ids = ramp._childParameterIDs;
            if (count < 0 || ids == null || ids.Count != 3L * count) return false;
            if (count == 0) return true;
            if (ramp._parmInfo.instanceLength != 3) return false;

            for (int i = 0; i < ids.Count; ++i)
            {
                HEU_ParameterData child = GetParameter(ids[i]);
                if (child == null || child.ParentID != ramp.ParmID
                    || child._parmInfo.instanceNum != ramp._parmInfo.instanceStartOffset + i / 3)
                    return false;

                bool integer = child.IsInt();
                int offset = integer ? child._parmInfo.intValuesIndex : child._parmInfo.floatValuesIndex;
                if (integer ? _paramInts == null : _paramFloats == null) return false;
                int limit = integer ? _paramInts.Length : _paramFloats.Length;
                if (child.ParmSize != (child.IsColor() ? 3 : 1) || offset < 0 || offset > limit - child.ParmSize)
                    return false;

                if (i % 3 == 2)
                {
                    if (!child.IsInt() || child._intValues == null || child._intValues.Length != 1)
                        return false;
                }
                else if (i % 3 == 1 && ramp.IsColorRamp())
                {
                    if (!child.IsColor()) return false;
                }
                else if (!child.IsFloat() || child._floatValues == null || child._floatValues.Length != 1)
                    return false;
            }
            return true;
        }

        internal void RestoreRampPreview(HEU_ParameterData ramp)
        {
            SetupRampParameter(ramp);
            _recacheUI = true;
        }

        private void SetupRampParameter(HEU_ParameterData rampParameter)
        {
            if (!HasValidRampLayout(rampParameter))
            {
                HEU_Logger.LogWarningFormat("Incomplete ramp data for {0}. Skipping preview until recook.", rampParameter._labelName);
                return;
            }

            if (rampParameter._parmInfo.rampType == HAPI_RampType.HAPI_RAMPTYPE_COLOR)
            {
                // Get all children that are points, and use their info to set the gradient color keys

                // instanceCount is the # of points, and therefore # of color keys
                GradientColorKey[] colorKeys = new GradientColorKey[rampParameter._parmInfo.instanceCount];

                int pointStartOffset = rampParameter._parmInfo.instanceStartOffset;

                // Unity only supports global GradientMode for the Gradient. Not per point.
                // Also there is only Fixed or Blend avaiable.
                // Therefore we use Blend unless all points in Houdini are Constant, in which case we use Fixed.
                GradientMode gradientMode = GradientMode.Fixed;

                int numChildren = rampParameter._childParameterIDs.Count;
                for (int i = 0; i < numChildren; ++i)
                {
                    HEU_ParameterData childParam = GetParameter(rampParameter._childParameterIDs[i]);
                    Debug.Assert(childParam != null && childParam._parmInfo.isChildOfMultiParm,
                        "Expected valid child for MultiParm: " + rampParameter._labelName);

                    int pointIndex = childParam._parmInfo.instanceNum;
                    if (pointIndex >= pointStartOffset && ((pointIndex - pointStartOffset) < colorKeys.Length))
                    {
                        if (childParam._parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_FLOAT)
                        {
                            // Point position
                            Debug.Assert(childParam._floatValues != null && childParam._floatValues.Length == 1,
                                "Only expecting a single float for ramp position.");
                            colorKeys[pointIndex - pointStartOffset].time = childParam._floatValues[0];
                        }
                        else if (childParam._parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_COLOR)
                        {
                            // Point color
                            colorKeys[pointIndex - pointStartOffset].color = childParam._color;
                        }
                        else if (childParam._parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_INT)
                        {
                            // Point interpolation
                            if (childParam._intValues[0] != 0)
                            {
                                gradientMode = GradientMode.Blend;
                            }
                        }
                    }
                }

                rampParameter._gradient = new Gradient();
                // A Unity gradient cannot represent fewer than two color keys.
                if (colorKeys.Length >= 2)
                    rampParameter._gradient.colorKeys = colorKeys;
                rampParameter._gradient.mode = gradientMode;
            }
            else if (rampParameter._parmInfo.rampType == HAPI_RampType.HAPI_RAMPTYPE_FLOAT)
            {
                int numPts = rampParameter._parmInfo.instanceCount;
                int pointStartOffset = rampParameter._parmInfo.instanceStartOffset;

                List<int> interpolationValues = new List<int>();
                int indexAdded = 0;

                // First create the animation curve and set point positions and values
                rampParameter._animCurve = new AnimationCurve();
                for (int pt = 0; pt < numPts; ++pt)
                {
                    HEU_ParameterData posParamData = GetParameter(rampParameter._childParameterIDs[pt * 3 + 0]);
                    HEU_ParameterData valueParamData = GetParameter(rampParameter._childParameterIDs[pt * 3 + 1]);

                    int pointIndex = posParamData._parmInfo.instanceNum;
                    if (pointIndex >= pointStartOffset && ((pointIndex - pointStartOffset) < numPts))
                    {
                        float position = posParamData._floatValues[0];
                        float value = valueParamData._floatValues[0];

                        // AddKey returns index that was added, or -1 if already have the value
                        // Note that Unity's Animation Curve doesn't allow for duplicate position-value pairs
                        indexAdded = rampParameter._animCurve.AddKey(position, value);
                        if (indexAdded >= 0)
                        {
                            HEU_ParameterData interpParamData = GetParameter(rampParameter._childParameterIDs[pt * 3 + 2]);
                            interpolationValues.Insert(indexAdded, interpParamData._intValues[0]);
                        }
                    }
                }

                // Setting tangent mode seems to work better after all points are added.
                HEU_HAPIUtility.SetAnimationCurveTangentModes(rampParameter._animCurve, interpolationValues);
            }
        }

        internal bool UploadValuesToHoudini(HEU_SessionBase session, HEU_HoudiniAsset parentAsset, bool bDoCheck = true,
            bool bForceUploadInputs = false)
        {
            if (!AreParametersValid())
            {
                return false;
            }

            //HEU_Logger.LogFormat("UploadValuesToHAPI(bDoCheck = {0})", bDoCheck);

            // Check if parameters changed (unless bDoCheck is false).
            // Upload ints and floats are arrays.
            // Upload strings individually.

            // Get the node info
            HAPI_NodeInfo nodeInfo = new HAPI_NodeInfo();
            bool bResult = session.GetNodeInfo(_nodeID, ref nodeInfo);
            if (!bResult)
            {
                return false;
            }

            // A changed native layout can shift even unrelated offsets. Let the next
            // cook regenerate the complete cache rather than writing through stale indices.
            if ((_paramFloats == null || _paramInts == null || _paramStrings == null
                || nodeInfo.parmFloatValueCount != _paramFloats.Length || nodeInfo.parmIntValueCount != _paramInts.Length
                || nodeInfo.parmStringValueCount != _paramStrings.Length) && _parameterList.Exists(p => p.IsRamp()))
            {
                RequiresRegeneration = true;
                HEU_Logger.LogWarning("Parameter storage changed. Skipping this upload and refreshing from Houdini.");
                return false;
            }

            var invalidRamps = InvalidRampIDs(true);
            foreach (HEU_ParameterData parameterData in _parameterList)
            {
                if (invalidRamps != null && invalidRamps.Contains(parameterData.ParentID)) continue;
                switch (parameterData._parmInfo.type)
                {
                    case HAPI_ParmType.HAPI_PARMTYPE_INT:
                    case HAPI_ParmType.HAPI_PARMTYPE_BUTTON:
                    {
                        if (!bDoCheck || !HEU_GeneralUtility.DoArrayElementsMatch(_paramInts, parameterData._parmInfo.intValuesIndex,
                                parameterData._intValues, 0, parameterData.ParmSize))
                        {
                            //HEU_Logger.LogFormat("Int changed from {0} to {1}", _paramInts[parameterData._parmInfo.intValuesIndex], parameterData._intValues[0]);

                            if (!session.SetParamIntValues(_nodeID, ref parameterData._intValues, parameterData._parmInfo.intValuesIndex,
                                    parameterData.ParmSize))
                            {
                                return ReportUploadFailure(parameterData);
                            }

                            Array.Copy(parameterData._intValues, 0, _paramInts, parameterData._parmInfo.intValuesIndex, parameterData.ParmSize);
                        }

                        break;
                    }
                    case HAPI_ParmType.HAPI_PARMTYPE_FLOAT:
                    {
                        if (!bDoCheck || !HEU_GeneralUtility.DoArrayElementsMatch(_paramFloats, parameterData._parmInfo.floatValuesIndex,
                                parameterData._floatValues, 0, parameterData.ParmSize))
                        {
                            //HEU_Logger.LogFormat("Float changed to from {0} to {1}", _paramFloats[parameterData._parmInfo.floatValuesIndex], parameterData._floatValues[0]);

                            if (!session.SetParamFloatValues(_nodeID, ref parameterData._floatValues, parameterData._parmInfo.floatValuesIndex,
                                    parameterData.ParmSize))
                            {
                                return ReportUploadFailure(parameterData);
                            }

                            Array.Copy(parameterData._floatValues, 0, _paramFloats, parameterData._parmInfo.floatValuesIndex, parameterData.ParmSize);
                        }

                        break;
                    }
                    case HAPI_ParmType.HAPI_PARMTYPE_STRING:
                    case HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE:
                    case HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_DIR:
                    case HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_GEO:
                    case HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_IMAGE:
                    {
                        if (!bDoCheck || !HEU_GeneralUtility.DoArrayElementsMatch(_paramStrings, parameterData._parmInfo.stringValuesIndex,
                                parameterData._stringValues, 0, parameterData.ParmSize))
                        {
                            //HEU_Logger.LogFormat("Updating string at {0} with value {1}", parameterData._parmInfo.stringValuesIndex, parameterData._stringValue);

                            // Update Houdini each string at a time
                            int numStrings = parameterData.ParmSize;
                            for (int i = 0; i < numStrings; ++i)
                            {
                                if (!session.SetParamStringValue(_nodeID, parameterData._stringValues[i], parameterData.ParmID, i))
                                {
                                    return false;
                                }
                            }

                            Array.Copy(parameterData._stringValues, 0, _paramStrings, parameterData._parmInfo.stringValuesIndex,
                                parameterData.ParmSize);
                        }

                        break;
                    }
                    case HAPI_ParmType.HAPI_PARMTYPE_TOGGLE:
                    {
                        int toggleInt = Convert.ToInt32(parameterData._toggle);
                        if (!bDoCheck || _paramInts[parameterData._parmInfo.intValuesIndex] != toggleInt)
                        {
                            if (!session.SetParamIntValue(_nodeID, parameterData._name, 0, toggleInt))
                            {
                                return false;
                            }

                            _paramInts[parameterData._parmInfo.intValuesIndex] = toggleInt;
                        }

                        break;
                    }
                    case HAPI_ParmType.HAPI_PARMTYPE_COLOR:
                    {
                        if (!bDoCheck
                            || _paramFloats[parameterData._parmInfo.floatValuesIndex] != parameterData._color[0]
                            || _paramFloats[parameterData._parmInfo.floatValuesIndex + 1] != parameterData._color[1]
                            || _paramFloats[parameterData._parmInfo.floatValuesIndex + 2] != parameterData._color[2]
                            || (parameterData.ParmSize == 4 && _paramFloats[parameterData._parmInfo.floatValuesIndex + 3] != parameterData._color[3]))
                        {
                            float[] tempColor = new float[parameterData.ParmSize];

                            tempColor[0] = parameterData._color[0];
                            tempColor[1] = parameterData._color[1];
                            tempColor[2] = parameterData._color[2];

                            if (parameterData.ParmSize == 4)
                            {
                                tempColor[3] = parameterData._color[3];
                            }

                            if (!session.SetParamFloatValues(_nodeID, ref tempColor, parameterData._parmInfo.floatValuesIndex,
                                    parameterData.ParmSize))
                            {
                                return ReportUploadFailure(parameterData);
                            }

                            Array.Copy(tempColor, 0, _paramFloats, parameterData._parmInfo.floatValuesIndex, parameterData.ParmSize);
                        }

                        break;
                    }
                    case HAPI_ParmType.HAPI_PARMTYPE_NODE:
                    {
                        if (!bDoCheck || (parameterData._paramInputNode.RequiresUpload) || bForceUploadInputs)
                        {
                            parameterData._paramInputNode.UploadInput(session);
                        }
                        else if (bDoCheck && parameterData._paramInputNode.HasInputNodeTransformChanged())
                        {
                            parameterData._paramInputNode.UploadInputObjectTransforms(session);
                        }

                        break;
                    }
                    default:
                    {
                        // Unsupported type
                        break;
                    }
                    // TODO: add support for rest of types
                }
            }

            return true;
        }

        internal void InsertInstanceToMultiParm(int unityParamIndex, int instanceIndex, int numInstancesToAdd)
        {
            _parameterModifiers.Add(HEU_ParameterModifier.GetNewModifier(HEU_ParameterModifier.ModifierAction.MULTIPARM_INSERT, unityParamIndex,
                instanceIndex, numInstancesToAdd));
        }

        internal void RemoveInstancesFromMultiParm(int unityParamIndex, int instanceIndex, int numInstancesToRemove)
        {
            _parameterModifiers.Add(HEU_ParameterModifier.GetNewModifier(HEU_ParameterModifier.ModifierAction.MULTIPARM_REMOVE, unityParamIndex,
                instanceIndex, numInstancesToRemove));
        }

        internal void ClearInstancesFromMultiParm(int unityParamIndex)
        {
            _parameterModifiers.Add(HEU_ParameterModifier.GetNewModifier(HEU_ParameterModifier.ModifierAction.MULTIPARM_CLEAR, unityParamIndex, 0,
                0));
        }

        internal bool HasModifiersPending()
        {
            return _parameterModifiers.Count > 0;
        }

        // Resolve fresh parameter IDs after insertion; cached IDs/indices can have shifted.
        private bool ReadCurrentParameterInfos(HEU_SessionBase session, out HAPI_ParmInfo[] infos)
        {
            HAPI_NodeInfo node;
            return ReadCurrentParameterInfos(session, out infos, out node);
        }

        private bool ReadCurrentParameterInfos(HEU_SessionBase session, out HAPI_ParmInfo[] infos, out HAPI_NodeInfo nodeInfo)
        {
            nodeInfo = new HAPI_NodeInfo();
            infos = null;
            if (!session.GetNodeInfo(_nodeID, ref nodeInfo)) return false;
            infos = new HAPI_ParmInfo[nodeInfo.parmCount];
            return HEU_GeneralUtility.GetArray1Arg(_nodeID, session.GetParams, infos, 0, infos.Length);
        }

        private bool FindAssetDropField(HEU_SessionBase session, HAPI_ParmInfo[] infos,
            int multiparmID, int instanceIndex, out int fieldID)
        {
            fieldID = -1;
            Dictionary<int, HAPI_ParmInfo> byID = new Dictionary<int, HAPI_ParmInfo>();
            foreach (HAPI_ParmInfo info in infos) byID[info.id] = info;
            foreach (HAPI_ParmInfo info in infos)
            {
                if (info.type != HAPI_ParmType.HAPI_PARMTYPE_STRING || info.size != 1
                    || info.choiceCount != 0 || info.tagCount == 0) continue;
                HAPI_ParmInfo owner = info;
                bool belongs = true;
                while (owner.parentId != multiparmID)
                {
                    HAPI_ParmInfo parent;
                    if (!byID.TryGetValue(owner.parentId, out parent)
                        || parent.type == HAPI_ParmType.HAPI_PARMTYPE_MULTIPARMLIST)
                    {
                        belongs = false;
                        break;
                    }
                    owner = parent;
                }
                if (!belongs || owner.instanceNum != instanceIndex) continue;
                bool hasTag = false;
                if (!session.ParmHasTag(_nodeID, info.id, "heuassetpath", ref hasTag)) return false;
                if (!hasTag) continue;
                if (fieldID >= 0 || info.disabled || info.invisible) return false;
                fieldID = info.id;
            }
            return fieldID >= 0;
        }

        private void ProcessAssetDrop(HEU_SessionBase session, HEU_ParameterData parameter,
            HEU_ParameterModifier modifier)
        {
            // Inspector batches already uploaded all fields before the first layout change.
            if (!modifier._isListEdit && !UploadValuesToHoudini(session, ParentAsset))
            {
                HEU_Logger.LogWarning("Unable to upload existing values; asset drop was cancelled.");
                return;
            }
            int inserted = 0;
            bool complete = false;
            try
            {
                // Probe one new entry first, including when the list was initially empty.
                for (int i = 0; i < modifier.AssetPaths.Length; ++i)
                {
                    int index = modifier.InstanceIndex + i;
                    if (!session.InsertMultiparmInstance(_nodeID, parameter._parmInfo.id, index)) return;
                    ++inserted;
                    HAPI_ParmInfo[] infos;
                    int fieldID;
                    if (!ReadCurrentParameterInfos(session, out infos)
                        || !FindAssetDropField(session, infos, parameter._parmInfo.id, index, out fieldID)
                        || !session.SetParamStringValue(_nodeID, modifier.AssetPaths[i], fieldID, 0)) return;
                }
                complete = true;
            }
            finally
            {
                if (!complete)
                {
                    // Roll back only this batch, leaving existing entries intact.
                    bool rolledBack = true;
                    for (int i = inserted - 1; i >= 0; --i)
                    {
                        if (!session.RemoveMultiParmInstance(_nodeID, parameter._parmInfo.id,
                            modifier.InstanceIndex + i)) rolledBack = false;
                    }
                    HEU_Logger.LogWarning(rolledBack
                        ? "Asset drop cancelled. Each entry must contain exactly one visible, enabled scalar string field tagged heuassetpath. Existing entries were kept."
                        : "Asset drop failed and could not remove every added entry. Inspect the multiparm before continuing.");
                }
                RequiresRegeneration = true;
            }
        }

        private bool ReportUploadFailure(HEU_ParameterData child)
        {
            HEU_ParameterData parent = GetParameterWithParmID(child.ParentID);
            if (parent != null && parent.IsRamp())
                return RampFailure(parent, child._parmInfo.instanceNum - parent._parmInfo.instanceStartOffset,
                    "write " + child._name);
            return false;
        }

        private bool RampFailure(HEU_ParameterData ramp, int row, string operation)
        {
            string point = row < 0 ? "" : ", point " + (row + 1);
            HEU_Logger.LogWarningFormat("Ramp {0} ({1}){2}: {3} failed. Refreshing from Houdini on cook.",
                ramp._labelName, ramp._name, point, operation);
            RequiresRegeneration = true;
            return false;
        }

        // Resolve the live parent and every child before using any HAPI storage offsets.
        private bool ReadRampFields(HEU_SessionBase session, HEU_ParameterData ramp, int count,
            out HAPI_ParmInfo[] fields, out HAPI_NodeInfo node)
        {
            fields = null;
            HAPI_ParmInfo[] infos;
            if (!ReadCurrentParameterInfos(session, out infos, out node))
                return RampFailure(ramp, -1, "read parameter layout");

            int first = ramp._parmInfo.instanceStartOffset;
            bool found = false;
            fields = new HAPI_ParmInfo[count * 3];
            var filled = new int[count];
            foreach (HAPI_ParmInfo field in infos)
            {
                if (field.id == ramp.ParmID)
                {
                    found = field.rampType == ramp._parmInfo.rampType && field.instanceCount == count
                        && field.instanceStartOffset == first && HEU_SessionManager.GetString(field.nameSH, session) == ramp._name;
                }
                if (field.parentId != ramp.ParmID) continue;
                int row = field.instanceNum - first;
                if (row < 0 || row >= count || filled[row] >= 3)
                    return RampFailure(ramp, row, "resolve child index");
                fields[row * 3 + filled[row]++] = field;
            }
            if (!found) return RampFailure(ramp, -1, "verify ramp identity and point count");

            int width = ramp.IsColorRamp() ? 3 : 1;
            var floats = new HashSet<int>();
            var ints = new HashSet<int>();
            for (int i = 0; i < count; ++i)
            {
                HAPI_ParmInfo position = fields[i * 3];
                HAPI_ParmInfo value = fields[i * 3 + 1];
                HAPI_ParmInfo mode = fields[i * 3 + 2];
                if (filled[i] != 3 || position.type != HAPI_ParmType.HAPI_PARMTYPE_FLOAT || position.size != 1
                    || position.floatValuesIndex < 0 || position.floatValuesIndex >= node.parmFloatValueCount
                    || !floats.Add(position.floatValuesIndex))
                    return RampFailure(ramp, i, "validate position");
                if (value.type != (ramp.IsColorRamp() ? HAPI_ParmType.HAPI_PARMTYPE_COLOR : HAPI_ParmType.HAPI_PARMTYPE_FLOAT)
                    || value.size != width || value.floatValuesIndex < 0 || value.floatValuesIndex > node.parmFloatValueCount - width)
                    return RampFailure(ramp, i, "validate value");
                for (int c = 0; c < width; ++c)
                    if (!floats.Add(value.floatValuesIndex + c)) return RampFailure(ramp, i, "validate value offset");
                if (mode.type != HAPI_ParmType.HAPI_PARMTYPE_INT || mode.size != 1
                    || mode.intValuesIndex < 0 || mode.intValuesIndex >= node.parmIntValueCount || !ints.Add(mode.intValuesIndex))
                    return RampFailure(ramp, i, "validate interpolation");
            }
            return true;
        }

        private bool WriteRampRows(HEU_SessionBase session, HEU_ParameterData ramp, HAPI_ParmInfo[] fields,
            int start, float[] values, int[] modes)
        {
            int width = ramp.IsColorRamp() ? 3 : 1;
            float[] time = new float[1];
            float[] data = new float[width];
            int[] interpolation = new int[1];
            for (int i = 0; i < values.Length / (width + 1); ++i)
            {
                int row = start + i;
                int offset = i * (width + 1);
                time[0] = values[offset];
                Array.Copy(values, offset + 1, data, 0, width);
                if (!session.SetParamFloatValues(_nodeID, ref time, fields[row * 3].floatValuesIndex, 1))
                    return RampFailure(ramp, row, "write position");
                if (!session.SetParamFloatValues(_nodeID, ref data, fields[row * 3 + 1].floatValuesIndex, width))
                    return RampFailure(ramp, row, "write value");
                if (modes == null) continue; // Older queued edits may omit an explicit mode.
                interpolation[0] = modes[i];
                if (!session.SetParamIntValues(_nodeID, ref interpolation, fields[row * 3 + 2].intValuesIndex, 1))
                    return RampFailure(ramp, row, "write interpolation");
            }
            return true;
        }

        private bool ApplyRampEdit(HEU_SessionBase session, HEU_ParameterData ramp, HEU_ParameterModifier edit, ref int count)
        {
            int first = ramp._parmInfo.instanceStartOffset;
            int row = edit.InstanceIndex - first;
            bool insert = edit._action == HEU_ParameterModifier.ModifierAction.MULTIPARM_INSERT;
            bool clear = edit._action == HEU_ParameterModifier.ModifierAction.MULTIPARM_CLEAR;
            int amount = clear ? count - 1 : edit.ModifierValue;
            if (clear) row = 1;
            if (clear && count <= 1) return true;
            if ((!insert && !clear && edit._action != HEU_ParameterModifier.ModifierAction.MULTIPARM_REMOVE)
                || row < 0 || row > count || amount <= 0 || (insert ? amount > int.MaxValue / 4 - count
                    : amount >= count || amount > count - row))
                return RampFailure(ramp, row, "validate " + edit._action);

            int target = insert ? count + amount : count - amount;
            int stride = ramp.IsColorRamp() ? 4 : 2;
            float[] values = edit._rampValues;
            int[] modes = edit._rampModes;
            if (modes != null && modes.Length == 0) modes = null;
            bool write = values != null && values.Length > 0;
            bool single = insert && amount == 1 && write && values.Length == stride;
            if ((write && !single && (values.Length != target * stride || modes == null || modes.Length != target))
                || (single && modes != null && modes.Length != 1) || (!write && modes != null))
                return RampFailure(ramp, row, "validate point data");
            if (write && !single && row != Math.Min(count, target))
                return RampFailure(ramp, row, "validate snapshot resize index");
            if (write)
                for (int i = 0; i < values.Length; ++i)
                    if (float.IsNaN(values[i]) || float.IsInfinity(values[i]))
                        return RampFailure(ramp, single ? row : i / stride, "validate finite values");

            HAPI_ParmInfo[] fields;
            HAPI_NodeInfo node;
            if (!ReadRampFields(session, ramp, count, out fields, out node)) return false;

            // Only edits that overwrite or remove existing rows need a recovery copy.
            // Read live values, not the Inspector's possibly edited preview.
            float[] saved = null;
            int[] savedModes = null;
            if (count > 0 && ((!insert && amount > 1) || (write && !single)))
            {
                float[] floats = new float[node.parmFloatValueCount];
                int[] ints = new int[node.parmIntValueCount];
                if (!HEU_GeneralUtility.GetArray1Arg(_nodeID, session.GetParamFloatValues, floats, 0, floats.Length)
                    || !HEU_GeneralUtility.GetArray1Arg(_nodeID, session.GetParamIntValues, ints, 0, ints.Length))
                    return RampFailure(ramp, row, "read original points");
                saved = new float[count * stride];
                savedModes = new int[count];
                for (int i = 0; i < count; ++i)
                {
                    saved[i * stride] = floats[fields[i * 3].floatValuesIndex];
                    Array.Copy(floats, fields[i * 3 + 1].floatValuesIndex, saved, i * stride + 1, stride - 1);
                    savedModes[i] = ints[fields[i * 3 + 2].intValuesIndex];
                }
            }

            int original = count;
            bool complete = false;
            try
            {
                for (int i = 0; i < amount; ++i)
                {
                    // Insert forward, remove in reverse. Surviving rows keep their indices.
                    int point = row + (insert ? i : amount - 1 - i);
                    if (insert ? !session.InsertMultiparmInstance(_nodeID, ramp.ParmID, first + point)
                               : !session.RemoveMultiParmInstance(_nodeID, ramp.ParmID, first + point))
                        return RampFailure(ramp, point, insert ? "insert" : "remove");
                    count += insert ? 1 : -1;
                }
                if (write && (!ReadRampFields(session, ramp, target, out fields, out node)
                    || !WriteRampRows(session, ramp, fields, single ? row : 0, values, modes))) return false;
                complete = true;
                return true;
            }
            finally
            {
                if (!complete && count != original)
                {
                    // HAPI has no transaction here. Undo only this ramp's changed rows.
                    bool restored = true;
                    while (count != original)
                    {
                        // Houdini refuses to remove the last remaining point.
                        if (insert && count <= 1)
                        {
                            restored = false;
                            break;
                        }
                        int point = insert ? row + count - original - 1 : row + amount - (original - count);
                        restored = insert ? session.RemoveMultiParmInstance(_nodeID, ramp.ParmID, first + point)
                                          : session.InsertMultiparmInstance(_nodeID, ramp.ParmID, first + point);
                        if (!restored) break;
                        count += insert ? -1 : 1;
                    }
                    if (restored && saved != null)
                        restored = ReadRampFields(session, ramp, original, out fields, out node)
                            && WriteRampRows(session, ramp, fields, 0, saved, savedModes);
                    if (!restored) RampFailure(ramp, row, "restore original points; inspect the recooked ramp");
                }
            }
        }

        /// <summary>
        /// Goes through all pending parameter modifiers and actions on them.
        /// Deferred way to modify the parameter list after UI drawing.
        /// </summary>
        internal void ProcessModifiers(HEU_SessionBase session)
        {
            if (!AreParametersValid())
            {
                return;
            }

            // HAPI metadata is refreshed after the cook, not between queued removals.
            var rampCounts = new Dictionary<int, int>();
            var failedRamps = new HashSet<int>();
            // Apply independent Inspector resizes from the end of the original layout.
            // An earlier list can shift the rows of a later list. Preserve command
            // order for legacy modifiers. The Inspector queues one edit per list.
            var edits = _parameterModifiers;
            if (edits.Count > 1 && edits.TrueForAll(edit => edit._isListEdit || edit._isRampSnapshot))
            {
                edits = new List<HEU_ParameterModifier>(edits);
                edits.Sort((left, right) => right.ParameterIndex.CompareTo(left.ParameterIndex));
            }
            foreach (HEU_ParameterModifier paramModifier in edits)
            {
                //HEU_Logger.LogFormat("Processing modifier {0}", paramModifier._action);

                HEU_ParameterData parameter = GetParameter(paramModifier.ParameterIndex);
                if (parameter == null)
                {
                    HEU_Logger.LogWarningFormat("Cannot apply {0}: missing parameter at index {1}.",
                        paramModifier._action, paramModifier.ParameterIndex);
                    RequiresRegeneration = true;
                    continue;
                }

                if (!parameter.IsRamp() && paramModifier._rampValues != null && paramModifier._rampValues.Length > 0)
                {
                    RampFailure(parameter, -1, "verify stale ramp target");
                    continue;
                }
                if (parameter.IsRamp())
                {
                    RequiresRegeneration = true;
                    if (failedRamps.Contains(parameter.ParmID)) continue;
                    int count;
                    if (!rampCounts.TryGetValue(parameter.ParmID, out count))
                        count = parameter._parmInfo.instanceCount;
                    if (!ApplyRampEdit(session, parameter, paramModifier, ref count))
                        failedRamps.Add(parameter.ParmID);
                    else
                        rampCounts[parameter.ParmID] = count;
                    continue;
                }

                if (paramModifier._action == HEU_ParameterModifier.ModifierAction.MULTIPARM_CLEAR)
                {
                    // Remove backwards using the HDA's first instance number (often 0 or 1).
                    int firstIndex = parameter._parmInfo.instanceStartOffset;
                    for (int i = parameter._parmInfo.instanceCount - 1; i >= 0; --i)
                    {
                        int lastIndex = firstIndex + i;
                        if (!session.RemoveMultiParmInstance(_nodeID, parameter._parmInfo.id, lastIndex))
                        {
                            HEU_Logger.LogWarningFormat("Unable to clear instances from MultiParm {0}", parameter._labelName);
                            break;
                        }
                    }

                    RequiresRegeneration = true;
                }
                else if (paramModifier._action == HEU_ParameterModifier.ModifierAction.MULTIPARM_INSERT)
                {
                    if (paramModifier.AssetPaths != null && paramModifier.AssetPaths.Length > 0)
                    {
                        ProcessAssetDrop(session, parameter, paramModifier);
                        continue;
                    }

                    // Insert new parameter instances at the specified index
                    // paramModifier._instanceIndex is the location to add at
                    // paramModifier._modifierValue is the number of new parameter instances to add
                    for (int i = 0; i < paramModifier.ModifierValue; ++i)
                    {
                        int insertIndex = paramModifier.InstanceIndex + i;
                        //HEU_Logger.Log("INSERTING instance index " + insertIndex);
                        if (!session.InsertMultiparmInstance(_nodeID, parameter._parmInfo.id, insertIndex))
                        {
                            HEU_Logger.LogWarningFormat("Unable to insert instance at {0} for MultiParm {1}", insertIndex, parameter._labelName);
                            break;
                        }
                    }

                    RequiresRegeneration = true;
                }
                else if (paramModifier._action == HEU_ParameterModifier.ModifierAction.MULTIPARM_REMOVE)
                {
                    // Remove parameter instances at the specified index
                    // paramModifier._modifierValue number of instances will be removed
                    // paramModifier._instanceIndex is the starting index to remove from
                    for (int i = 0; i < paramModifier.ModifierValue; ++i)
                    {
                        int removeIndex = paramModifier.InstanceIndex;
                        //HEU_Logger.Log("REMOVING instance index " + removeIndex);
                        if (!session.RemoveMultiParmInstance(_nodeID, parameter._parmInfo.id, removeIndex))
                        {
                            HEU_Logger.LogWarningFormat("Unable to remove instance at {0} for MultiParm {1}", removeIndex, parameter._labelName);
                            break;
                        }
                    }

                    RequiresRegeneration = true;
                }
                else if (paramModifier._action == HEU_ParameterModifier.ModifierAction.SET_FLOAT)
                {
                    string paramName = parameter._name;
                    session.SetParamFloatValue(_nodeID, paramName, paramModifier.InstanceIndex, paramModifier.FloatValue);

                    RequiresRegeneration = true;
                }
                else if (paramModifier._action == HEU_ParameterModifier.ModifierAction.SET_INT)
                {
                    string paramName = parameter._name;
                    session.SetParamIntValue(_nodeID, paramName, paramModifier.InstanceIndex, paramModifier.IntValue);

                    RequiresRegeneration = true;
                }
                else
                {
                    HEU_Logger.LogWarningFormat("Unsupported parameter modifier: {0}", paramModifier._action);
                }
            }

            _parameterModifiers.Clear();
        }

        /// <summary>
        /// Populate folder and input node parameter data from current parameter list.
        /// </summary>
        /// <param name="folderParams">Map to populate folder parameters</param>
        /// <param name="inputNodeParams">Map to populate input node parameters</param>
        internal void GetParameterDataForUIRestore(Dictionary<string, HEU_ParameterData> folderParams,
            Dictionary<string, HEU_InputNode> inputNodeParams)
        {
            foreach (HEU_ParameterData parmData in _parameterList)
            {
                if (parmData._parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_NODE)
                {
                    inputNodeParams[parmData._name] = parmData._paramInputNode;
                }
                else if (parmData._parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_FOLDER ||
                         parmData._parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_FOLDERLIST)
                {
                    folderParams[parmData._name] = parmData;
                }
            }
        }

        /// <summary>
        /// Returns list of connected input node gameobjects.
        /// </summary>
        /// <param name="inputNodeObjects">List to populate</param>
        internal void GetInputNodeConnectionObjects(List<GameObject> inputNodeObjects)
        {
            foreach (HEU_ParameterData parmData in _parameterList)
            {
                if (parmData._parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_NODE && parmData._paramInputNode != null &&
                    parmData._paramInputNode.InputObjects != null)
                {
                    foreach (HEU_InputObjectInfo input in parmData._paramInputNode.InputObjects)
                    {
                        if (input != null && input._gameObject != null)
                        {
                            inputNodeObjects.Add(input._gameObject);
                        }
                    }
                }
            }
        }

        internal void DownloadPresetData(HEU_SessionBase session)
        {
            byte[] presetData = null;
            if (session.GetPreset(_nodeID, out presetData))
            {
                _presetData = presetData;
            }
        }

        internal void UploadPresetData(HEU_SessionBase session)
        {
            if (_presetData != null && _presetData.Length > 0)
            {
                session.SetPreset(_nodeID, _presetData);
            }
        }

        internal void DownloadAsDefaultPresetData(HEU_SessionBase session)
        {
            byte[] presetData = null;
            if (session.GetPreset(_nodeID, out presetData))
            {
                _defaultPresetData = presetData;
            }
        }

        internal void UploadParameterInputs(HEU_SessionBase session, HEU_HoudiniAsset parentAsset, bool bForceUpdate)
        {
            foreach (HEU_ParameterData parmData in _parameterList)
            {
                if (parmData._parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_NODE && (bForceUpdate || parmData._paramInputNode.RequiresUpload))
                {
                    // Update the node ID as it might have changed (e.g. new session)
                    parmData._paramInputNode.SetInputNodeID(parentAsset.AssetID);

                    if (bForceUpdate)
                    {
                        parmData._paramInputNode.ResetConnectionForForceUpdate(session);
                    }

                    parmData._paramInputNode.UploadInput(session);
                }
            }
        }

        internal void UpdateTransformParameters(HEU_SessionBase session, ref HAPI_TransformEuler HAPITransform)
        {
            SyncParameterFromHoudini(session, "t");
            SyncParameterFromHoudini(session, "r");
            SyncParameterFromHoudini(session, "s");
        }

        internal void SyncParameterFromHoudini(HEU_SessionBase session, string parameterName)
        {
            HEU_ParameterData parameterData = GetParameter(parameterName);
            if (parameterData != null)
            {
                if (session.GetParamFloatValues(_nodeID, parameterData._floatValues, parameterData._parmInfo.floatValuesIndex,
                        parameterData.ParmSize))
                {
                    Array.Copy(parameterData._floatValues, 0, _paramFloats, parameterData._parmInfo.floatValuesIndex, parameterData.ParmSize);
                }
            }
        }

        /// <summary>
        /// Get the current parameter values from Houdini and store in
        /// the internal parameter value set. This is used for doing
        /// comparision of which values had changed after an Undo.
        /// </summary>
        internal void SyncInternalParametersForUndoCompare(HEU_SessionBase session)
        {
            HAPI_NodeInfo nodeInfo = new HAPI_NodeInfo();
            if (!session.GetNodeInfo(_nodeID, ref nodeInfo))
            {
                return;
            }

            HAPI_ParmInfo[] parmInfos = new HAPI_ParmInfo[nodeInfo.parmCount];
            if (!HEU_GeneralUtility.GetArray1Arg(_nodeID, session.GetParams, parmInfos, 0, nodeInfo.parmCount))
            {
                return;
            }

            _paramInts = new int[nodeInfo.parmIntValueCount];
            if (!HEU_GeneralUtility.GetArray1Arg(_nodeID, session.GetParamIntValues, _paramInts, 0, nodeInfo.parmIntValueCount))
            {
                return;
            }

            _paramFloats = new float[nodeInfo.parmFloatValueCount];
            if (!HEU_GeneralUtility.GetArray1Arg(_nodeID, session.GetParamFloatValues, _paramFloats, 0, nodeInfo.parmFloatValueCount))
            {
                return;
            }

            HAPI_StringHandle[] parmStringHandles = new HAPI_StringHandle[nodeInfo.parmStringValueCount];
            if (!HEU_GeneralUtility.GetArray1Arg(_nodeID, session.GetParamStringValues, parmStringHandles, 0, nodeInfo.parmStringValueCount))
            {
                return;
            }

            // Convert to actual strings
            _paramStrings = new string[nodeInfo.parmStringValueCount];
            for (int s = 0; s < nodeInfo.parmStringValueCount; ++s)
            {
                _paramStrings[s] = HEU_SessionManager.GetString(parmStringHandles[s], session);
            }

            _paramChoices = new HAPI_ParmChoiceInfo[nodeInfo.parmChoiceCount];
            if (!HEU_GeneralUtility.GetArray1Arg(_nodeID, session.GetParamChoiceValues, _paramChoices, 0, nodeInfo.parmChoiceCount))
            {
                return;
            }
        }

        internal void CleanUp()
        {
            //HEU_Logger.Log("Cleaning up parameters!");

            // For input parameters, notify removal
            foreach (HEU_ParameterData paramData in _parameterList)
            {
                if (paramData != null && paramData._paramInputNode != null)
                {
                    paramData._paramInputNode.NotifyParentRemovedInput();
                }
            }

            _validParameters = false;
            _regenerateParameters = false;

            _rootParameters = new List<int>();
            _parameterList = new List<HEU_ParameterData>();
            _parameterModifiers = new List<HEU_ParameterModifier>();

            _paramInts = null;
            _paramFloats = null;
            _paramStrings = null;
            _paramChoices = null;

            _presetData = null;
        }

        internal void ResetAllToDefault(HEU_SessionBase session)
        {
            foreach (HEU_ParameterData parameterData in _parameterList)
            {
                if (parameterData._parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_NODE)
                {
                    parameterData._paramInputNode.ResetInputNode(session);
                }
            }

            _presetData = _defaultPresetData;

            RequiresRegeneration = true;
        }

        public bool IsEquivalentTo(HEU_Parameters other)
        {
            bool bResult = true;

            string header = "HEU_Parameters";

            if (other == null)
            {
                HEU_Logger.LogError(header + " Not equivalent");
                return false;
            }

            HEU_TestHelpers.AssertTrueLogEquivalent(this._uiLabel, other._uiLabel, ref bResult, header, "_uiLabel");

            // Do not test raw parameter values as there can be intermediate / unsupported / unequal values for the same object
            // The main parameter check will be done in parameterList
            //HEU_TestHelpers.AssertTrueLogEquivalent(this._paramInts, other._paramInts, ref bResult, header, "_paramInts");
            //HEU_TestHelpers.AssertTrueLogEquivalent(this._paramFloats, other._paramFloats, ref bResult, header, "_paramFloats");
            //HEU_TestHelpers.AssertTrueLogEquivalent(this._paramStrings, other._paramStrings, ref bResult, header, "_paramString");

            // Skip parmChoices

            HEU_TestHelpers.AssertTrueLogEquivalent(this._parameterList, other._parameterList, ref bResult, header, "_parameterList");

            HEU_TestHelpers.AssertTrueLogEquivalent(this._parameterModifiers, other._parameterModifiers, ref bResult, header, "_parameterModifiers");


            HEU_TestHelpers.AssertTrueLogEquivalent(this._regenerateParameters, other._regenerateParameters, ref bResult, header,
                "_regenerateParameters");


            // Preset data doesn't seem to be the same for different components
            // HEU_TestHelpers.AssertTrueLogEquivalent(this._presetData.IsEquivalentArray(other._presetData), ref bResult, header, "_presetData");
            // HEU_TestHelpers.AssertTrueLogEquivalent(this._defaultPresetData, other._defaultPresetData, ref bResult, header, "_defaultPresetData");

            HEU_TestHelpers.AssertTrueLogEquivalent(this._validParameters, other._validParameters, ref bResult, header, "_validParameters");

            HEU_TestHelpers.AssertTrueLogEquivalent(this._showParameters, other._showParameters, ref bResult, header, "_showParameters");


            // Skip _materialKey

            return bResult;
        }
    }
} // HoudiniEngineUnity