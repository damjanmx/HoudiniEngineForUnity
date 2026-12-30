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

// Uncomment to profile
// #define HEU_PROFILER_ON

using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using System;

namespace HoudiniEngineUnity
{
    /// <summary>
    /// Custom editor to draw HDA parameters.
    /// This will handle all the drawing for all parameters in an HDA.
    /// Requires an HEU_Parameters that has been properly setup with parameter hierarchy.
    /// </summary>
    [CustomEditor(typeof(HEU_Parameters))]
    public class HEU_ParameterUI : Editor
    {
        // Cache reference to the currently selected HDA's parameter object
        private HEU_Parameters _parameters;

        // Cached list of parameter objects property
        private List<int> _rootParameters = null;
        private List<HEU_ParameterData> _parameterList = null;

        // Layout constants
        private const float _multiparmPlusMinusWidth = 40f;

        public enum UIDataFieldType
        {
            UNKNOWN,
            LIST_INT,
            INT_ARRAY,
            FLOAT_ARRAY,
            STRING_ARRAY,
            INPUT_NODE,

            BOOL,
            INT,
            COLOR,
            GRADIENT,
            ANIM_CURVE
        };

        // Wrapper for arrays to make sure that we use the correct get/set function
        // (Because if we don't, then undo gets bugged)
        public class ArrayWrapper<T>
        {
            private T[] _array;

            private Action<T> _preGetCallback;
            private Action<T> _preSetCallback;
            private UnityEngine.Object _undoObject;

            public ArrayWrapper(T[] array, UnityEngine.Object undoObject)
            {
                this._array = array;
                this._undoObject = undoObject;
            }

            public T this[int i]
            {
                get => _array[i];

                set
                {
                    if (value.Equals(_array[i]))
                    {
                        return;
                    }

                    if (_undoObject != null)
                    {
                        Undo.RecordObject(_undoObject, "Changed array value");
                    }

                    _array[i] = value;
                }
            }

            public int Length()
            {
                return _array.Length;
            }
        }

        public class UIDataField
        {
            public UIDataFieldType _fieldType;

            public HEU_Parameters _parameters;

            private ArrayWrapper<int> _intArrayValue;

            public ArrayWrapper<int> IntArrayValue
            {
                get
                {
                    if (_fieldType != UIDataFieldType.INT_ARRAY)
                    {
                        HEU_Logger.LogError("Error: Field type incorrect!");
                    }


                    return _intArrayValue;
                }
            }

            private ArrayWrapper<float> _floatArrayValue;

            public ArrayWrapper<float> FloatArrayValue
            {
                get
                {
                    if (_fieldType != UIDataFieldType.FLOAT_ARRAY)
                    {
                        HEU_Logger.LogError("Error: Field type incorrect!: " + _fieldType);
                    }

                    return _floatArrayValue;
                }
            }

            private ArrayWrapper<string> _stringArrayValue;

            public ArrayWrapper<string> StringArrayValue
            {
                get
                {
                    if (_fieldType != UIDataFieldType.STRING_ARRAY)
                    {
                        HEU_Logger.LogError("Error: Field type incorrect!");
                    }

                    return _stringArrayValue;
                }
            }

            private List<int> _listIntValue; // Usually used for child indices

            public List<int> ListIntValue
            {
                get
                {
                    if (_fieldType != UIDataFieldType.LIST_INT)
                    {
                        HEU_Logger.LogError("Error: Field type incorrect!");
                    }

                    return _listIntValue;
                }
            }


            private HEU_InputNode _inputNodeValue;

            public HEU_InputNode InputNodeValue
            {
                get
                {
                    if (_fieldType != UIDataFieldType.INPUT_NODE)
                    {
                        HEU_Logger.LogError("Error: Field type incorrect!");
                    }

                    return _inputNodeValue;
                }
            }


            // STRUCTURE OBJECTS:
            // Note: Because these are structs, need to make sure to use callback if it is used
            private int _intValue;
            private Action<int> _intValueCallback;

            public int IntValue
            {
                get
                {
                    if (_fieldType != UIDataFieldType.INT)
                    {
                        HEU_Logger.LogError("Error: Field type incorrect!");
                    }

                    return _intValue;
                }
                set
                {
                    if (value == _intValue)
                    {
                        return;
                    }

                    Undo.RecordObject(_parameters, "Changed Int value");
                    _intValue = value;
                    if (this._intValueCallback != null)
                    {
                        this._intValueCallback(value);
                        EditorUtility.SetDirty(_parameters);
                    }
                }
            }


            private bool _boolValue;
            private Action<bool> _boolValueCallback;

            public bool BoolValue
            {
                get
                {
                    if (_fieldType != UIDataFieldType.BOOL)
                    {
                        HEU_Logger.LogError("Error: Field type incorrect!");
                    }

                    return _boolValue;
                }
                set
                {
                    if (value == _boolValue)
                    {
                        return;
                    }

                    Undo.RecordObject(_parameters, "Changed bool value");
                    _boolValue = value;
                    if (this._boolValueCallback != null)
                    {
                        this._boolValueCallback(value);
                        EditorUtility.SetDirty(_parameters);
                    }
                }
            }

            private Color _colorValue;
            private Action<Color> _colorValueCallback;

            public Color ColorValue
            {
                get
                {
                    if (_fieldType != UIDataFieldType.COLOR)
                    {
                        HEU_Logger.LogError("Error: Field type incorrect!");
                    }

                    return _colorValue;
                }
                set
                {
                    if (_colorValue.Equals(value))
                    {
                        return;
                    }

                    Undo.RecordObject(_parameters, "Changed Color value");
                    _colorValue = value;
                    if (this._colorValueCallback != null)
                    {
                        this._colorValueCallback(value);
                        EditorUtility.SetDirty(_parameters);
                    }
                }
            }

            // These are classes that are used like structs due to assignment
            private Gradient _gradientValue;
            private Action<Gradient> _gradientValueCallback;

            public Gradient GradientValue
            {
                get
                {
                    if (_fieldType != UIDataFieldType.GRADIENT)
                    {
                        HEU_Logger.LogError("Error: Field type incorrect!");
                    }

                    return _gradientValue;
                }

                set
                {
                    if (value.Equals(_gradientValue))
                    {
                        return;
                    }

                    Undo.RecordObject(_parameters, "Changed Gradient value");

                    _gradientValue = value;
                    if (this._gradientValueCallback != null)
                    {
                        this._gradientValueCallback(value);
                        EditorUtility.SetDirty(_parameters);
                    }
                }
            }


            private AnimationCurve _animCurveValue;
            private Action<AnimationCurve> _animCurveValueCallback;

            public AnimationCurve AnimCurveValue
            {
                get
                {
                    if (_fieldType != UIDataFieldType.ANIM_CURVE)
                    {
                        HEU_Logger.LogError("Error: Field type incorrect!");
                    }

                    return _animCurveValue;
                }
                set
                {
                    if (_animCurveValue.Equals(value))
                    {
                        return;
                    }

                    Undo.RecordObject(_parameters, "Changed Anim curve value");

                    _animCurveValue = value;
                    if (this._animCurveValueCallback != null)
                    {
                        this._animCurveValueCallback(value);
                        EditorUtility.SetDirty(_parameters);
                    }
                }
            }

            public void SetValue(int intValue, Action<int> callback)
            {
                this._intValue = intValue;
                this._intValueCallback = callback;
                this._fieldType = UIDataFieldType.INT;
            }

            public void SetValue(bool boolValue, Action<bool> callback)
            {
                this._boolValue = boolValue;
                this._boolValueCallback = callback;
                this._fieldType = UIDataFieldType.BOOL;
            }

            public void SetValue(Color colorValue, Action<Color> callback)
            {
                this._colorValue = colorValue;
                this._colorValueCallback = callback;
                this._fieldType = UIDataFieldType.COLOR;
            }


            public void SetValue(List<int> list)
            {
                this._listIntValue = list;
                this._fieldType = UIDataFieldType.LIST_INT;
            }

            public void SetValue(Gradient gradient, Action<Gradient> callback)
            {
                this._gradientValue = gradient;
                this._gradientValueCallback = callback;
                this._fieldType = UIDataFieldType.GRADIENT;
            }

            public void SetValue(AnimationCurve animationCurve, Action<AnimationCurve> callback)
            {
                this._animCurveValue = animationCurve;
                this._animCurveValueCallback = callback;
                this._fieldType = UIDataFieldType.ANIM_CURVE;
            }

            public void SetValue(int[] value)
            {
                this._fieldType = UIDataFieldType.INT_ARRAY;
                this._intArrayValue = new ArrayWrapper<int>(value, _parameters);
            }

            public void SetValue(float[] value)
            {
                this._floatArrayValue = new ArrayWrapper<float>(value, _parameters);
                this._fieldType = UIDataFieldType.FLOAT_ARRAY;
            }

            public void SetValue(string[] value)
            {
                this._stringArrayValue = new ArrayWrapper<string>(value, _parameters);
                this._fieldType = UIDataFieldType.STRING_ARRAY;
            }

            public void SetValue(HEU_InputNode inputNode)
            {
                this._inputNodeValue = inputNode;
                this._fieldType = UIDataFieldType.INPUT_NODE;
            }
        };

        // Store cached SerializedProperties of a HEU_ParameterData class, and store as list
        private class HEU_ParameterUICache
        {
            public HEU_ParameterData _parameterData;

            public HAPI_ParmType _paramType;


            public UIDataField _primaryValue = new UIDataField();
            public UIDataField _secondaryValue = new UIDataField();

            // For multiparm instance, this would be its index into the multiparm list
            public bool _rampPreviewIncomplete;
            public HEU_ParameterData _interpolationRamp;
            public int _instanceIndex = -1;

            // For multiparm instance, this is the index of the parameter for this instance
            public int _paramIndexForInstance = -1;

            public List<HEU_ParameterUICache> _childrenCache;

            public GUIContent[] _tabLabels;

            // List of objects for string-based asset paths
            public List<UnityEngine.Object> _assetObjects;

            public HEU_ParameterUICache(HEU_Parameters parameters)
            {
                this._primaryValue._parameters = parameters;
                this._secondaryValue._parameters = parameters;
            }
        }

        private List<HEU_ParameterUICache> _parameterCache;

        private List<HEU_ParameterModifier> _parameterModifiers => _parameters.ParameterModifiers;

        private static GUIStyle _sliderStyle;
        private static GUIStyle _sliderThumbStyle;


        private void OnEnable()
        {
            _parameters = target as HEU_Parameters;
            //Debug.Assert(_parameters != null, "Target is not HEU_Parameters");
        }

        private HEU_ParameterData _pendingPathParameter;
        private string _pendingPath;

        private void OnDisable()
        {
            _pendingPathParameter = null;
            _pendingPath = null;
            _rootParameters = null;
            _parameterList = null;

            _parameterCache = null;
        }

        public override void OnInspectorGUI()
        {
            // First check if serialized properties need to be cached
            if (_parameterCache == null || _parameters.RecacheUI)
            {
#if HEU_PROFILER_ON
		float profileTime = Time.realtimeSinceStartup;
#endif
                CacheProperties();
#if HEU_PROFILER_ON
		HEU_Logger.Log("PARAMETER UI GENERATION TIME: " + (Time.realtimeSinceStartup - profileTime));
#endif
            }

            InitializeGUIStyles();

            float previousFieldWidth = EditorGUIUtility.fieldWidth;
            EditorGUIUtility.fieldWidth = 100;

            // Now draw the cached properties

            EditorGUI.BeginChangeCheck();

            // Apply the result inside the owning Inspector's change check, so manual
            // and automatic cooking behave just like editing the text field.
            if (_pendingPathParameter != null)
            {
                HEU_ParameterData parameter = _pendingPathParameter;
                string path = _pendingPath;
                _pendingPathParameter = null;
                _pendingPath = null;
                if (IsCurrentPathParameter(parameter) && parameter._stringValues[0] != path)
                {
                    var values = new ArrayWrapper<string>(parameter._stringValues, _parameters);
                    values[0] = path;
                    GUI.changed = true;
                }
            }

            HEU_EditorUI.BeginSection();

            // Draw all the parameters. Start at root parameters, and draw their children recursively.
            _parameters.ShowParameters = HEU_EditorUI.DrawFoldOut(_parameters.ShowParameters, _parameters._uiLabel);
            if (_parameters.ShowParameters)
            {
                if (!_parameters.AreParametersValid())
                {
                    EditorGUILayout.LabelField(
                        "Parameters haven't been generated or failed to generate.\nPlease Recook or Rebuild to regenerate them!",
                        GUILayout.MinHeight(35));
                }
                else if (_parameters.RequiresRegeneration || _parameterModifiers.Exists(edit => !edit._isRampSnapshot && !edit._isListEdit))
                {
                    // Other modifiers still require a full layout refresh.
                    EditorGUILayout.LabelField("Parameters have changed.\nPlease Recook to upload them to Houdini!",
                        GUILayout.MinHeight(35));
                }
                else
                {
                    foreach (HEU_ParameterUICache paramCache in _parameterCache)
                    {
                        DrawParamUICache(paramCache);
                    }
                }
            }

            HEU_EditorUI.EndSection();

            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
            }

            EditorGUIUtility.fieldWidth = previousFieldWidth;
        }

        private static void InitializeGUIStyles()
        {
            if (_sliderStyle == null)
            {
                _sliderStyle = new GUIStyle(GUI.skin.horizontalSlider);
            }

            if (_sliderThumbStyle == null)
            {
                _sliderThumbStyle = new GUIStyle(GUI.skin.horizontalSliderThumb);
            }
        }

        private void CacheProperties()
        {
            //HEU_Logger.Log("Cacheing Properties");
            serializedObject.Update();

            // Flag that we've cached
            _parameters.RecacheUI = false;
            _rootParameters = _parameters.RootParameters;

            _parameterList = _parameters.GetParameters();

            // Cache each parameter based on its type
            _parameterCache = new List<HEU_ParameterUICache>();
            int paramCount = _rootParameters.Count;
            for (int i = 0; i < paramCount; ++i)
            {
                // Get each root level index
                int childListIndex = _rootParameters[i];

                // Find the parameter data associated with the index
                HEU_ParameterData childParameter = _parameterList[childListIndex];

                HEU_ParameterUICache newParamUI = ProcessParamUICache(childListIndex);
                if (newParamUI != null)
                {
                    _parameterCache.Add(newParamUI);
                }
            }
        }

        private HEU_ParameterUICache ProcessParamUICache(int parameterIndex)
        {
            // Get the actual parameter data associated with this parameter
            HEU_ParameterData parameterData = _parameters.GetParameter(parameterIndex);

            HEU_ParameterUICache newParamUICache = null;
            if (parameterData.IsMultiParam())
            {
                newParamUICache = ProcessMultiParamUICache(parameterData);
            }
            else if (parameterData.IsContainer())
            {
                newParamUICache = ProcessContainerParamUICache(parameterData);
            }
            else
            {
                newParamUICache = ProcessLeafParameterCache(parameterData);
            }

            return newParamUICache;
        }

        private HEU_ParameterUICache ProcessMultiParamUICache(HEU_ParameterData parameterData)
        {
            HEU_ParameterUICache paramUICache = null;

            if (parameterData.IsRamp())
            {
                paramUICache = new HEU_ParameterUICache(_parameters);
                paramUICache._parameterData = parameterData;
                if (!_parameters.HasValidRampLayout(parameterData)) return paramUICache;

                paramUICache._primaryValue.SetValue(parameterData._childParameterIDs);
                if (parameterData.IsColorRamp())
                    paramUICache._secondaryValue.SetValue(parameterData._gradient, grad => parameterData._gradient = grad);
                else
                    paramUICache._secondaryValue.SetValue(parameterData._animCurve, curve => parameterData._animCurve = curve);

                // Publish only a complete set of rows; partial caches shift subsequent indices.
                var rows = new List<HEU_ParameterUICache>(parameterData._childParameterIDs.Count);
                foreach (int id in parameterData._childParameterIDs)
                {
                    HEU_ParameterUICache child = ProcessParamUICache(id);
                    if (child == null) return paramUICache;
                    child._paramIndexForInstance = rows.Count % 3;
                    if (child._paramIndexForInstance == 2) child._interpolationRamp = parameterData;
                    child._instanceIndex = child._parameterData._parmInfo.instanceNum;
                    rows.Add(child);
                }
                paramUICache._childrenCache = rows;
                paramUICache._rampPreviewIncomplete = PendingRampSnapshot(parameterData) == null
                    && !CanPreviewRamp(parameterData, rows);
            }
            else
            {
                paramUICache = new HEU_ParameterUICache(_parameters);
                paramUICache._parameterData = parameterData;

                paramUICache._primaryValue.SetValue(parameterData._childParameterIDs);

                if (paramUICache._primaryValue.ListIntValue != null)
                {
                    paramUICache._childrenCache = new List<HEU_ParameterUICache>();

                    for (int i = 0; i < paramUICache._primaryValue.ListIntValue.Count; ++i)
                    {
                        int childIndex = paramUICache._primaryValue.ListIntValue[i];
                        HEU_ParameterData childParameter = _parameterList[childIndex];
                        if (childParameter != null)
                        {
                            HEU_ParameterUICache newChildParamUI = ProcessParamUICache(childIndex);

                            if (newChildParamUI != null)
                            {
                                paramUICache._childrenCache.Add(newChildParamUI);

                                newChildParamUI._instanceIndex = newChildParamUI._parameterData._parmInfo.instanceNum;
                                newChildParamUI._paramIndexForInstance =
                                    newChildParamUI._parameterData._parmInfo.childIndex;
                            }
                        }
                    }
                }
            }

            return paramUICache;
        }

        private HEU_ParameterUICache ProcessContainerParamUICache(HEU_ParameterData parameterData)
        {
            HEU_ParameterUICache paramUICache = new HEU_ParameterUICache(_parameters);
            paramUICache._parameterData = parameterData;

            //HEU_Logger.LogFormat("Container: name={0}, type={1}, size={2}, chidlren={3}", parameterData._name, parameterData._parmInfo.type, parameterData._parmInfo.size, parameterData._childParameterIDs.Count);

            paramUICache._primaryValue.SetValue(parameterData._childParameterIDs);
            if (paramUICache._primaryValue.ListIntValue != null && paramUICache._primaryValue.ListIntValue.Count > 0)
            {
                paramUICache._secondaryValue.SetValue(parameterData._showChildren,
                    (showChildren) => parameterData._showChildren = showChildren);

                paramUICache._childrenCache = new List<HEU_ParameterUICache>();

                // Process child parameters
                for (int i = 0; i < paramUICache._primaryValue.ListIntValue.Count; ++i)
                {
                    int childIndex = paramUICache._primaryValue.ListIntValue[i];

                    HEU_ParameterData childParameterProperty = _parameterList[childIndex];
                    if (childParameterProperty != null)
                    {
                        HEU_ParameterUICache newChildUICache = ProcessParamUICache(childIndex);
                        if (newChildUICache != null)
                        {
                            paramUICache._childrenCache.Add(newChildUICache);
                        }
                    }
                }

                // Fill in children (folder) labels for folder list
                if (paramUICache._parameterData._parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_FOLDERLIST)
                {
                    paramUICache._tabLabels = new GUIContent[paramUICache._childrenCache.Count];
                    for (int i = 0; i < paramUICache._childrenCache.Count; ++i)
                    {
                        paramUICache._tabLabels[i] =
                            new GUIContent(paramUICache._childrenCache[i]._parameterData._labelName,
                                GetFormattedTooltip(paramUICache._childrenCache[i]._parameterData));
                    }

                    paramUICache._secondaryValue.SetValue(parameterData._tabSelectedIndex,
                        (selectedIndex) => parameterData._tabSelectedIndex = selectedIndex);
                }
            }

            return paramUICache;
        }

        private HEU_ParameterUICache ProcessLeafParameterCache(HEU_ParameterData parameterData)
        {
            HEU_ParameterUICache paramUICache = new HEU_ParameterUICache(_parameters);
            paramUICache._parameterData = parameterData;

            paramUICache._paramType = parameterData._parmInfo.type;

            if (paramUICache._paramType == HAPI_ParmType.HAPI_PARMTYPE_INT)
            {
                paramUICache._primaryValue.SetValue(parameterData._intValues);

                if (parameterData._parmInfo.choiceCount > 0 && parameterData._parmInfo.scriptType !=
                    HAPI_PrmScriptType.HAPI_PRM_SCRIPT_TYPE_BUTTONSTRIP)
                {
                    paramUICache._secondaryValue.SetValue(parameterData._choiceValue,
                        (choice) => parameterData._choiceValue = choice);
                }
            }
            else if (paramUICache._paramType == HAPI_ParmType.HAPI_PARMTYPE_FLOAT)
            {
                paramUICache._primaryValue.SetValue(parameterData._floatValues);
            }
            else if (paramUICache._paramType == HAPI_ParmType.HAPI_PARMTYPE_STRING)
            {
                paramUICache._primaryValue.SetValue(parameterData._stringValues);

                if (parameterData.IsAssetPath())
                {
                    // For asset paths, load and cache the assets if we have valid paths.
                    int numItems = paramUICache._primaryValue.StringArrayValue.Length();
                    paramUICache._assetObjects = new List<UnityEngine.Object>(numItems);
                    for (int i = 0; i < numItems; ++i)
                    {
                        string stringValue = paramUICache._primaryValue.StringArrayValue[i];
                        if (!string.IsNullOrEmpty(stringValue))
                        {
                            paramUICache._assetObjects.Add(
                                HEU_AssetDatabase.LoadAssetAtPath(stringValue, typeof(UnityEngine.Object)));
                        }
                        else
                        {
                            paramUICache._assetObjects.Add(null);
                        }
                    }
                }
                else if (parameterData._parmInfo.choiceCount > 0)
                {
                    paramUICache._secondaryValue.SetValue(parameterData._choiceValue,
                        (int a) => { parameterData._choiceValue = a; });
                }
            }
            else if (paramUICache._paramType == HAPI_ParmType.HAPI_PARMTYPE_TOGGLE)
            {
                paramUICache._primaryValue.SetValue(parameterData._toggle, (bool a) => { parameterData._toggle = a; });
            }
            else if (paramUICache._paramType == HAPI_ParmType.HAPI_PARMTYPE_COLOR)
            {
                paramUICache._primaryValue.SetValue(parameterData._color,
                    (Color col) => { parameterData._color = col; });
            }
            else if (paramUICache._paramType == HAPI_ParmType.HAPI_PARMTYPE_BUTTON)
            {
                paramUICache._primaryValue.SetValue(parameterData._intValues);
            }
            else if (paramUICache._paramType == HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE ||
                     paramUICache._paramType == HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_GEO
                     || paramUICache._paramType == HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_DIR ||
                     paramUICache._paramType == HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_IMAGE)
            {
                paramUICache._primaryValue.SetValue(parameterData._stringValues);
            }
            else if (paramUICache._paramType == HAPI_ParmType.HAPI_PARMTYPE_NODE)
            {
                paramUICache._primaryValue.SetValue(parameterData._paramInputNode);
            }
            else if (paramUICache._paramType == HAPI_ParmType.HAPI_PARMTYPE_LABEL)
            {
                paramUICache._primaryValue.SetValue(parameterData._stringValues);
            }
            else if (paramUICache._paramType == HAPI_ParmType.HAPI_PARMTYPE_SEPARATOR)
            {
                // Allow these
            }
            else
            {
                // Ignore all others (null out the cache)
                paramUICache = null;
            }

            return paramUICache;
        }

        private void DrawParamUICache(HEU_ParameterUICache paramCache, bool bDrawFoldout = true)
        {
            using (var disabledGroup = new EditorGUI.DisabledGroupScope(paramCache._parameterData._parmInfo.disabled))
            {
                if (paramCache._parameterData.IsMultiParam())
                {
                    DrawMultiParamUICache(paramCache);
                }
                else if (paramCache._parameterData.IsContainer())
                {
                    DrawContainerParamUICache(paramCache, bDrawFoldout);
                }
                else
                {
                    DrawLeafParamUICache(paramCache);
                }
            }
        }

        private void DrawArrayPropertyStringPath(string labelString, string helpString,
            ArrayWrapper<string> stringValues, List<UnityEngine.Object> assetObjects)
        {
            // Arrays are drawn with a label, and rows of object paths.

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(new GUIContent(labelString, helpString));

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    int numElements = stringValues.Length();
                    int maxElementsPerRow = 4;

                    GUILayout.BeginHorizontal();
                    {
                        for (int i = 0; i < numElements; ++i)
                        {
                            if (i > 0 && i % maxElementsPerRow == 0)
                            {
                                GUILayout.EndHorizontal();
                                GUILayout.BeginHorizontal();
                            }

                            UnityEngine.Object newAssetObject = null;
                            if (i < assetObjects.Count)
                            {
                                newAssetObject = EditorGUILayout.ObjectField(assetObjects[i],
                                    typeof(UnityEngine.Object), false);
                                if (newAssetObject != assetObjects[i])
                                {
                                    // Since its just a string parm, we only need to store the path to asset
                                    stringValues[i] = HEU_AssetDatabase.GetAssetPath(newAssetObject);
                                    assetObjects[i] = newAssetObject;
                                }
                            }
                            else
                            {
                                stringValues[i] = null;
                            }
                        }
                    }
                    GUILayout.EndHorizontal();
                }
            }
        }

        private void DrawArrayPropertyString(string labelString, string helpString, ArrayWrapper<string> stringsValue)
        {
            // Arrays are drawn with a label, and rows of values.

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(new GUIContent(labelString, helpString));

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    int numElements = stringsValue.Length();
                    int maxElementsPerRow = 4;

                    GUILayout.BeginHorizontal();
                    {
                        for (int i = 0; i < numElements; ++i)
                        {
                            if (i > 0 && i % maxElementsPerRow == 0)
                            {
                                GUILayout.EndHorizontal();
                                GUILayout.BeginHorizontal();
                            }

                            stringsValue[i] = EditorGUILayout.DelayedTextField(stringsValue[i]);
                        }
                    }
                    GUILayout.EndHorizontal();
                }
            }
        }

        private void DrawArrayPropertyInt(string labelString, string helpString, ArrayWrapper<int> intsValue)
        {
            // Arrays are drawn with a label, and rows of values.

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(new GUIContent(labelString, helpString));

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    int numElements = intsValue.Length();
                    int maxElementsPerRow = 4;

                    GUILayout.BeginHorizontal();
                    {
                        for (int i = 0; i < numElements; ++i)
                        {
                            if (i > 0 && i % maxElementsPerRow == 0)
                            {
                                GUILayout.EndHorizontal();
                                GUILayout.BeginHorizontal();
                            }

                            intsValue[i] = EditorGUILayout.DelayedIntField(intsValue[i]);
                        }
                    }
                    GUILayout.EndHorizontal();
                }
            }
        }

        private void DrawArrayPropertyFloat(string labelString, string helpString, ArrayWrapper<float> floatsValue)
        {
            // Arrays are drawn with a label, and rows of values.

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(new GUIContent(labelString, helpString));

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    int numElements = floatsValue.Length();
                    int maxElementsPerRow = 4;

                    EditorGUILayout.BeginHorizontal();
                    {
                        for (int i = 0; i < numElements; ++i)
                        {
                            if (i > 0 && i % maxElementsPerRow == 0)
                            {
                                EditorGUILayout.EndHorizontal();
                                EditorGUILayout.BeginHorizontal();
                            }

                            floatsValue[i] = EditorGUILayout.DelayedFloatField(floatsValue[i]);
                        }
                    }
                    EditorGUILayout.EndHorizontal();
                }
            }
        }

        private void DrawContainerParamUICache(HEU_ParameterUICache paramUICache, bool bDrawFoldout = true)
        {
            HEU_ParameterData parameterData = paramUICache._parameterData;

            if (paramUICache._childrenCache != null)
            {
                if (paramUICache._parameterData._parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_FOLDERLIST &&
                    paramUICache._childrenCache.Count > 1)
                {
                    // For folder list with multiple children, draw as tabs

                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    {
                        int tabChoice = GUILayout.Toolbar(paramUICache._secondaryValue.IntValue,
                            paramUICache._tabLabels);
                        if (tabChoice >= 0 && tabChoice < paramUICache._childrenCache.Count)
                        {
                            paramUICache._secondaryValue.IntValue = tabChoice;
                            DrawParamUICache(paramUICache._childrenCache[paramUICache._secondaryValue.IntValue], false);
                        }
                    }
                    EditorGUILayout.EndVertical();
                }
                else
                {
                    // Otherwise draw as foldout, unless requested not to (latter case when drawing folder under a folder list)

                    // If folder list, then only have 1 child, so don't draw as foldout. Also due to using paramUICache._secondaryValue
                    // as tab index rather than foldout show/hide state.
                    if (paramUICache._parameterData._parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_FOLDERLIST ||
                        string.IsNullOrEmpty(parameterData._labelName))
                    {
                        bDrawFoldout = false;
                    }

                    if (bDrawFoldout)
                    {
                        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                        paramUICache._secondaryValue.BoolValue = EditorGUILayout.Foldout(
                            paramUICache._secondaryValue.BoolValue,
                            new GUIContent(parameterData._labelName, GetFormattedTooltip(parameterData)), true,
                            EditorStyles.foldout);
                    }

                    if (!bDrawFoldout || paramUICache._secondaryValue.BoolValue)
                    {
                        foreach (HEU_ParameterUICache paramCache in paramUICache._childrenCache)
                        {
                            DrawParamUICache(paramCache);
                        }
                    }

                    if (bDrawFoldout)
                    {
                        EditorGUILayout.EndVertical();
                    }
                }
            }
        }

        private bool IsCurrentPathParameter(HEU_ParameterData parameter)
        {
            // A rebuild or multiparm resize can replace the row while the picker is open.
            if (this == null || _parameters == null || _parameterCache == null) return false;
            var parameters = _parameters.GetParameters();
            int index = parameter._unityIndex;
            return parameters != null && index >= 0 && index < parameters.Count
                && ReferenceEquals(parameters[index], parameter)
                && parameter._stringValues != null && parameter._stringValues.Length > 0;
        }

        private void BrowsePath(HEU_ParameterData parameterData)
        {
            if (!IsCurrentPathParameter(parameterData)) return;
            string currentPath = parameterData._stringValues[0];
            HAPI_ParmType parmType = parameterData._parmInfo.type;
            string filePattern = parameterData._fileTypeInfo;
            if (string.IsNullOrEmpty(filePattern))
            {
                filePattern = "*";
            }
            else
            {
                filePattern.Replace(" ", ";");
                if (filePattern.StartsWith("*."))
                {
                    filePattern = filePattern.Substring(2);
                }
                else if (filePattern.StartsWith("*"))
                {
                    filePattern = filePattern.Substring(1);
                }
            }

            string userFilePath = null;
            if (parameterData._parmInfo.permissions == HAPI_Permissions.HAPI_PERMISSIONS_WRITE_ONLY)
            {
                if (parmType == HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_DIR)
                {
                    userFilePath = EditorUtility.SaveFolderPanel("Select Folder", currentPath, "");
                }
                else
                {
                    userFilePath = EditorUtility.SaveFilePanel("Select File", currentPath, "",
                        filePattern);
                }
            }
            else
            {
                if (parmType == HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_DIR)
                {
                    userFilePath = EditorUtility.OpenFolderPanel("Select Folder", currentPath, "");
                }
                else
                {
                    userFilePath =
                        EditorUtility.OpenFilePanel("Select File", currentPath, filePattern);
                }
            }

            if (string.IsNullOrEmpty(userFilePath) || userFilePath == currentPath
                || !IsCurrentPathParameter(parameterData)) return;

            _pendingPathParameter = parameterData;
            _pendingPath = userFilePath;
            Repaint();
        }

        private void DrawLeafParamUICache(HEU_ParameterUICache paramUICache)
        {
            // This is a leaf parameter. So draw based on type.

            HEU_ParameterData parameterData = paramUICache._parameterData;

            HAPI_ParmType parmType = paramUICache._paramType;
            if (parmType == HAPI_ParmType.HAPI_PARMTYPE_INT)
            {
                ArrayWrapper<int> intsValue = paramUICache._primaryValue.IntArrayValue;

                if (parameterData._parmInfo.choiceCount > 0 && parameterData._parmInfo.scriptType !=
                    HAPI_PrmScriptType.HAPI_PRM_SCRIPT_TYPE_BUTTONSTRIP)
                {
                    // Ramp edits can precede a cook. Never copy the previous popup selection
                    // over a newer mode written by the curve or gradient editor.
                    if (paramUICache._interpolationRamp != null)
                    {
                        int mode = EditorGUILayout.IntPopup(
                            new GUIContent(parameterData._labelName, GetFormattedTooltip(parameterData)),
                            intsValue[0], parameterData._choiceLabels, parameterData._choiceIntValues);
                        if (mode != intsValue[0])
                        {
                            intsValue[0] = mode;
                            paramUICache._secondaryValue.IntValue = mode;
                            _parameters.RestoreRampPreview(paramUICache._interpolationRamp);
                        }
                        return;
                    }

                    // Drop-down choice list for INTs

                    // Get the current choice value
                    // Draw it as an int popup, passing in the user options (_choiceLabels), and the corresponding Houdini values (_choiceIntValues)
                    paramUICache._secondaryValue.IntValue = EditorGUILayout.IntPopup(
                        new GUIContent(parameterData._labelName, GetFormattedTooltip(parameterData)),
                        paramUICache._secondaryValue.IntValue, parameterData._choiceLabels,
                        parameterData._choiceIntValues);

                    // No need to check, just always updated with latest choiceProperty
                    if (intsValue[0] != paramUICache._secondaryValue.IntValue)
                    {
                        //HEU_Logger.LogFormat("Setting int property {0} from {1} to {2}", parameterData._labelName, intsProperty.GetArrayElementAtIndex(0).intValue, parameterData._choiceIntValues[choiceProperty.intValue]);
                        intsValue[0] = paramUICache._secondaryValue.IntValue;
                    }
                }
                else if (parameterData._parmInfo.choiceCount > 0 && parameterData._parmInfo.scriptType ==
                         HAPI_PrmScriptType.HAPI_PRM_SCRIPT_TYPE_BUTTONSTRIP)
                {
                    int currentValue = paramUICache._primaryValue.IntArrayValue[0];
                    int newValue = 0;

                    EditorGUILayout.BeginToggleGroup(parameterData._labelName, true);
                    for (int i = 0; i < parameterData._parmInfo.choiceCount; i++)
                    {
                        int andValue = (currentValue & (1 << i));
                        bool toggleOn = andValue > 0;

                        GUIContent labels = parameterData._choiceLabels[i];
                        toggleOn = EditorGUILayout.Toggle(labels, toggleOn);

                        if (toggleOn)
                        {
                            newValue += (1 << i);
                        }
                    }

                    EditorGUILayout.EndToggleGroup();

                    if (newValue != currentValue)
                    {
                        paramUICache._primaryValue.IntValue = newValue;
                        intsValue[0] = newValue;
                    }
                }
                else
                {
                    if (intsValue.Length() == 1)
                    {
                        bool bHasUIMinMax = (parameterData.HasUIMin() && parameterData.HasUIMax());

                        int value = intsValue[0];

                        EditorGUILayout.BeginHorizontal();
                        {
                            value = EditorGUILayout.DelayedIntField(
                                new GUIContent(parameterData._labelName, GetFormattedTooltip(parameterData)), value,
                                GUILayout.ExpandWidth(!bHasUIMinMax));
                            if (bHasUIMinMax)
                            {
                                value = Mathf.RoundToInt(GUILayout.HorizontalSlider(value,
                                    (int)Mathf.Min(value, parameterData.IntUIMin),
                                    (int)Mathf.Max(value, parameterData.IntUIMax), _sliderStyle, _sliderThumbStyle));
                            }
                        }
                        EditorGUILayout.EndHorizontal();

                        if (parameterData.HasMin())
                        {
                            value = Mathf.Max(parameterData.IntMin, value);
                        }

                        if (parameterData.HasMax())
                        {
                            value = Mathf.Min(parameterData.IntMax, value);
                        }

                        if (value != intsValue[0])
                        {
                            if (HEU_PluginSettings.CookOnMouseUp && _parameters != null &&
                                _parameters.ParentAsset != null && !HEU_EditorUtility.ReleasedMouse())
                            {
                                _parameters.ParentAsset.PendingAutoCookOnMouseRelease = true;
                            }
                        }

                        intsValue[0] = value;
                    }
                    else
                    {
                        // Multiple ints. Display label, then each element.

                        DrawArrayPropertyInt(parameterData._labelName, GetFormattedTooltip(parameterData), intsValue);
                    }
                }
            }
            else if (parmType == HAPI_ParmType.HAPI_PARMTYPE_FLOAT)
            {
                ArrayWrapper<float> floatsValue = paramUICache._primaryValue.FloatArrayValue;

                if (floatsValue.Length() == 1)
                {
                    // Draw single float as either a slider (if min & max are available, or simply as a field)

                    bool bHasUIMinMax = (parameterData.HasUIMin() && parameterData.HasUIMax());

                    float value = floatsValue[0];

                    EditorGUILayout.BeginHorizontal();
                    {
                        value = EditorGUILayout.DelayedFloatField(
                            new GUIContent(parameterData._labelName, GetFormattedTooltip(parameterData)), value,
                            GUILayout.ExpandWidth(!bHasUIMinMax));
                        if (bHasUIMinMax)
                        {
                            value = GUILayout.HorizontalSlider(value, Mathf.Min(value, parameterData.FloatUIMin),
                                Mathf.Max(value, parameterData.FloatUIMax), _sliderStyle, _sliderThumbStyle);
                        }
                    }
                    EditorGUILayout.EndHorizontal();

                    if (parameterData.HasMin())
                    {
                        value = Mathf.Max(parameterData.FloatMin, value);
                    }

                    if (parameterData.HasMax())
                    {
                        value = Mathf.Min(parameterData.FloatMax, value);
                    }

                    if (value != floatsValue[0])
                    {
                        if (HEU_PluginSettings.CookOnMouseUp && _parameters != null &&
                            _parameters.ParentAsset != null && !HEU_EditorUtility.ReleasedMouse())
                        {
                            _parameters.ParentAsset.PendingAutoCookOnMouseRelease = true;
                        }
                    }

                    floatsValue[0] = value;
                }
                else
                {
                    // Multiple floats. Display label, then each element.

                    DrawArrayPropertyFloat(parameterData._labelName, GetFormattedTooltip(parameterData), floatsValue);
                }
            }
            else if (parmType == HAPI_ParmType.HAPI_PARMTYPE_STRING)
            {
                ArrayWrapper<string> stringsValue = paramUICache._primaryValue.StringArrayValue;

                if (parameterData._parmInfo.choiceCount > 0)
                {
                    // Dropdown choice list for STRINGS

                    // Get the current choice value

                    // Draw it as an int popup, passing in the user options (_choiceLabels), and the corresponding Houdini values (_choiceIntValues)
                    paramUICache._secondaryValue.IntValue = EditorGUILayout.IntPopup(
                        new GUIContent(parameterData._labelName, GetFormattedTooltip(parameterData)),
                        paramUICache._secondaryValue.IntValue, parameterData._choiceLabels,
                        parameterData._choiceIntValues);

                    // choiceProperty.intValue now holds the user's choice, so just update it
                    stringsValue[0] = parameterData._choiceStringValues[paramUICache._secondaryValue.IntValue];
                }
                else if (parameterData.IsAssetPath())
                {
                    DrawArrayPropertyStringPath(parameterData._labelName, GetFormattedTooltip(parameterData),
                        stringsValue, paramUICache._assetObjects);
                }
                else
                {
                    // Draw strings as list or singularly, or as asset path
                    DrawArrayPropertyString(parameterData._labelName, GetFormattedTooltip(parameterData), stringsValue);
                }
            }
            else if (parmType == HAPI_ParmType.HAPI_PARMTYPE_TOGGLE)
            {
                paramUICache._primaryValue.BoolValue = EditorGUILayout.Toggle(
                    new GUIContent(parameterData._labelName, GetFormattedTooltip(parameterData)),
                    paramUICache._primaryValue.BoolValue);
            }
            else if (parmType == HAPI_ParmType.HAPI_PARMTYPE_COLOR)
            {
                if (HEU_PluginSettings.UseHDRColor)
                {
                    paramUICache._primaryValue.ColorValue = EditorGUILayout.ColorField(
                        new GUIContent(parameterData._labelName, GetFormattedTooltip(parameterData)),
                        paramUICache._primaryValue.ColorValue, true, true, true);
                }
                else
                {
                    paramUICache._primaryValue.ColorValue = EditorGUILayout.ColorField(
                        new GUIContent(parameterData._labelName, GetFormattedTooltip(parameterData)),
                        paramUICache._primaryValue.ColorValue);
                }
            }
            else if (parmType == HAPI_ParmType.HAPI_PARMTYPE_BUTTON)
            {
                ArrayWrapper<int> intValues = paramUICache._primaryValue.IntArrayValue;
                Debug.Assert(intValues.Length() == 1, "Button parameter property should have only a single value!");

                if (GUILayout.Button(new GUIContent(parameterData._labelName, GetFormattedTooltip(parameterData))))
                {
                    intValues[0] = intValues[0] == 0 ? 1 : 0;
                }
            }
            else if (parmType == HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE || parmType ==
                                                                       HAPI_ParmType.HAPI_PARMTYPE_PATH_FILE_GEO
                                                                       || parmType == HAPI_ParmType
                                                                           .HAPI_PARMTYPE_PATH_FILE_DIR ||
                                                                       parmType == HAPI_ParmType
                                                                           .HAPI_PARMTYPE_PATH_FILE_IMAGE)
            {
                GUIStyle boxStyle = HEU_EditorUI.GetGUIStyle("Groupbox", 4, 0);
                using (new EditorGUILayout.VerticalScope(boxStyle))
                {
                    GUIContent labelContent =
                        new GUIContent(parameterData._labelName, GetFormattedTooltip(parameterData));
                    EditorGUILayout.LabelField(labelContent);

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        ArrayWrapper<string> stringsValue = paramUICache._primaryValue.StringArrayValue;
                        stringsValue[0] = EditorGUILayout.DelayedTextField(stringsValue[0]);

                        GUIStyle buttonStyle = HEU_EditorUI.GetNewButtonStyle_MarginPadding(0, 0);
                        if (GUILayout.Button("...", buttonStyle, GUILayout.Width(30), GUILayout.Height(18)))
                        {
                            // Native dialogs can reset the Inspector's open IMGUI layout groups.
                            EditorApplication.delayCall += () => BrowsePath(parameterData);
                        }
                    }
                }
            }
            else if (parmType == HAPI_ParmType.HAPI_PARMTYPE_SEPARATOR)
            {
                // Drawing twice give Unity's version more vertical space (similar to Houdini separator size)
                HEU_EditorUI.DrawSeparator();
                HEU_EditorUI.DrawSeparator();
            }
            else if (parmType == HAPI_ParmType.HAPI_PARMTYPE_LABEL)
            {
                //SerializedProperty stringsProperty = paramUICache._primaryValue;
                //HEU_EditorUI.DrawHeadingLabel(stringsProperty.GetArrayElementAtIndex(0).stringValue);
                // Replaced above with this as it seems to be the correct label value
                HEU_EditorUI.DrawHeadingLabel(parameterData._labelName, GetFormattedTooltip(parameterData));
            }
            else if (parmType == HAPI_ParmType.HAPI_PARMTYPE_NODE)
            {
                HEU_InputNode inputNode = paramUICache._primaryValue.InputNodeValue;
                if (inputNode != null)
                {
                    HEU_InputNodeUI.EditorDrawInputNode(inputNode);
                }
            }
            else
            {
                //HEU_Logger.LogFormat("Param name={0}, type={1}, folderType={2}", parameterData._labelName, parameterData._parmInfo.type, parameterData._parmInfo.fo);
            }
        }

        private void DrawMultiParamUICache(HEU_ParameterUICache paramUICache)
        {
            // Multiparams are drawn in its own section. Not doing foldout for it.

            HEU_ParameterData parameterData = paramUICache._parameterData;

            if (parameterData.IsRamp() && (paramUICache._childrenCache == null
                || paramUICache._childrenCache.Count != 3L * parameterData._parmInfo.instanceCount
                || (parameterData.IsColorRamp() ? parameterData._gradient == null : parameterData._animCurve == null)))
            {
                EditorGUILayout.HelpBox(parameterData._labelName + ": Incomplete ramp data. Recook to refresh this ramp.",
                    MessageType.Warning);
                return;
            }

            if (parameterData.IsRamp() && parameterData._parmInfo.instanceCount == 0)
            {
                using (new GUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(new GUIContent(parameterData._labelName, GetFormattedTooltip(parameterData)));
                    if (GUILayout.Button("Add First Point"))
                    {
                        AddMultiParmModifierProperty(HEU_ParameterModifier.ModifierAction.MULTIPARM_INSERT,
                            parameterData._unityIndex, parameterData._parmInfo.instanceStartOffset, 1);
                    }
                }
                return;
            }

            if (parameterData._parmInfo.rampType == HAPI_RampType.HAPI_RAMPTYPE_COLOR)
            {
                DrawColorRampParamUICache(paramUICache);
            }
            else if (parameterData._parmInfo.rampType == HAPI_RampType.HAPI_RAMPTYPE_FLOAT)
            {
                DrawFloatRampParamUICache(paramUICache);
            }
            else
            {
                // Only the cooked rows have valid HAPI fields. Display pending changes
                // separately and lock index-based actions until the layout is refreshed.
                var pending = _parameterModifiers.Find(edit =>
                    edit._isListEdit && edit.ParameterIndex == parameterData._unityIndex);
                bool lockLayout = pending != null;

                int numInstances = parameterData._parmInfo.instanceCount;
                int oldNumInstances = numInstances;

                int instanceStartOfset = parameterData._parmInfo.instanceStartOffset;

                GUILayout.BeginVertical(EditorStyles.helpBox);
                {
                    // Show the top level information for a MultiParam:
                    using (new EditorGUI.DisabledScope(lockLayout))
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.PrefixLabel(new GUIContent(parameterData._labelName,
                            GetFormattedTooltip(parameterData)));
                        int requested = EditorGUILayout.DelayedIntField(numInstances);
                        if (!lockLayout) numInstances = Math.Max(0, requested);

                        if (GUILayout.Button("+"))
                        {
                            numInstances++;
                        }
                        else if (numInstances > 0 && GUILayout.Button("-"))
                        {
                            numInstances--;
                        }
                        else if (numInstances > 0 && GUILayout.Button("Clear"))
                        {
                            numInstances = 0;
                        }
                    }

                    // If number of instances have changed, add the modifier to handle it after UI is drawn
                    if (numInstances == 0 && oldNumInstances > 0)
                    {
                        // Notify to clear all instances
                        QueueListEdit(HEU_ParameterModifier.ModifierAction.MULTIPARM_CLEAR,
                            parameterData._unityIndex, 0, 0);
                    }
                    else if (oldNumInstances > numInstances)
                    {
                        // Notify to remove last set of instances
                        int removeNum = (oldNumInstances - numInstances);
                        QueueListEdit(HEU_ParameterModifier.ModifierAction.MULTIPARM_REMOVE,
                            parameterData._unityIndex, instanceStartOfset + numInstances, removeNum);
                    }
                    else if (oldNumInstances < numInstances)
                    {
                        // Notify to insert new instances at end
                        QueueListEdit(HEU_ParameterModifier.ModifierAction.MULTIPARM_INSERT,
                            parameterData._unityIndex, instanceStartOfset + oldNumInstances,
                            (numInstances - oldNumInstances));
                    }
                    // Committing a delayed count can coincide with a click or drop.
                    bool countChanged = numInstances != oldNumInstances;
                    // Draw the current cooked layout even on the event that queued an edit.
                    if (paramUICache._childrenCache != null)
                    {
                        for (int i = 0; i < paramUICache._childrenCache.Count; ++i)
                        {
                            HEU_ParameterUICache childUICache = paramUICache._childrenCache[i];
                            using (new EditorGUILayout.HorizontalScope())
                            {
                                if (childUICache._paramIndexForInstance == 0)
                                {
                                    using (new EditorGUI.DisabledScope(lockLayout || countChanged))
                                    {
                                        if (GUILayout.Button("x", GUILayout.Width(_multiparmPlusMinusWidth)))
                                        {
                                            QueueListEdit(HEU_ParameterModifier.ModifierAction.MULTIPARM_REMOVE,
                                                parameterData._unityIndex, childUICache._instanceIndex, 1);
                                        }
                                        else if (GUILayout.Button("+", GUILayout.Width(_multiparmPlusMinusWidth)))
                                        {
                                            QueueListEdit(HEU_ParameterModifier.ModifierAction.MULTIPARM_INSERT,
                                                parameterData._unityIndex, childUICache._instanceIndex, 1);
                                        }
                                    }
                                }
                                DrawParamUICache(childUICache);
                            }
                        }
                    }
                    if (pending != null) DrawPendingListEdit(pending);
                    if (!countChanged && (pending == null || HasDroppedAssets(pending)))
                        DrawMultiParmAssetDropArea(parameterData, pending);
                }
                GUILayout.EndVertical();
            }
        }

        private HEU_ParameterModifier QueueListEdit(HEU_ParameterModifier.ModifierAction action,
            int parameterIndex, int instanceIndex, int count)
        {
            Undo.RecordObject(_parameters, "Edit multiparm");
            var edit = AddMultiParmModifierProperty(action, parameterIndex, instanceIndex, count);
            edit._isListEdit = true;
            EditorUtility.SetDirty(_parameters);
            GUI.changed = true;
            return edit;
        }

        private static bool HasDroppedAssets(HEU_ParameterModifier edit)
        {
            return edit.AssetPaths != null && edit.AssetPaths.Length > 0;
        }

        private void DrawPendingListEdit(HEU_ParameterModifier edit)
        {
            bool dropped = HasDroppedAssets(edit);
            string operation = edit._action == HEU_ParameterModifier.ModifierAction.MULTIPARM_CLEAR
                ? "Clear all entries"
                : (edit._action == HEU_ParameterModifier.ModifierAction.MULTIPARM_INSERT ? "Add " : "Remove ")
                    + edit.ModifierValue + (edit.ModifierValue == 1 ? " entry" : " entries")
                    + " at index " + edit.InstanceIndex;
            EditorGUILayout.HelpBox("Pending: " + operation + ". Press Recook to apply.", MessageType.Info);
            if (dropped)
            {
                foreach (string path in edit.AssetPaths)
                    EditorGUILayout.LabelField(new GUIContent(System.IO.Path.GetFileName(path), path));
            }
            if (GUILayout.Button("Cancel Pending List Changes"))
            {
                Undo.RecordObject(_parameters, "Cancel multiparm edit");
                _parameterModifiers.Remove(edit);
                EditorUtility.SetDirty(_parameters);
                GUI.changed = true;
            }
        }

        private void DrawMultiParmAssetDropArea(HEU_ParameterData multiparm, HEU_ParameterModifier pending)
        {
            // Empty multiparms have no child metadata until an instance is inserted.
            // The session-side batch validates their template before assigning any paths.
            if (multiparm._parmInfo.instanceCount > 0)
            {
                int matches = 0;
                foreach (HEU_ParameterData child in _parameterList)
                {
                    HEU_ParameterData owner = child;
                    while (owner != null && owner._parmInfo.parentId != multiparm._parmInfo.id)
                    {
                        owner = _parameters.GetParameterWithParmID(owner._parmInfo.parentId);
                        if (owner != null && owner.IsMultiParam())
                        {
                            owner = null;
                            break;
                        }
                    }
                    if (owner != null && owner._parmInfo.instanceNum == multiparm._parmInfo.instanceStartOffset
                        && child.IsAssetPath() && child._parmInfo.type == HAPI_ParmType.HAPI_PARMTYPE_STRING
                        && child._parmInfo.size == 1 && child._parmInfo.choiceCount == 0)
                    {
                        ++matches;
                    }
                }
                if (matches != 1) return;
            }

            Rect dropRect = GUILayoutUtility.GetRect(new GUIContent("Drop assets here to add entries"),
                EditorStyles.helpBox, GUILayout.Height(36), GUILayout.ExpandWidth(true));
            GUI.Box(dropRect, new GUIContent("Drop assets here to add entries",
                "Append one entry per Project asset. Requires one scalar asset-path field per entry."),
                EditorStyles.helpBox);
            Event evt = Event.current;
            if (!GUI.enabled || !dropRect.Contains(evt.mousePosition)
                || (evt.type != EventType.DragUpdated && evt.type != EventType.DragPerform)) return;

            List<string> paths = new List<string>();
            foreach (UnityEngine.Object obj in DragAndDrop.objectReferences)
            {
                string path = AssetDatabase.GetAssetPath(obj);
                if (!string.IsNullOrEmpty(path) && EditorUtility.IsPersistent(obj)
                    && !AssetDatabase.IsValidFolder(path) && !paths.Contains(path))
                {
                    paths.Add(path);
                }
            }
            DragAndDrop.visualMode = paths.Count > 0 ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
            if (evt.type == EventType.DragPerform && paths.Count > 0)
            {
                DragAndDrop.AcceptDrag();
                if (pending == null)
                {
                    pending = QueueListEdit(HEU_ParameterModifier.ModifierAction.MULTIPARM_INSERT,
                        multiparm._unityIndex, multiparm._parmInfo.instanceStartOffset + multiparm._parmInfo.instanceCount,
                        paths.Count);
                }
                else
                {
                    Undo.RecordObject(_parameters, "Append multiparm assets");
                    paths.InsertRange(0, pending.AssetPaths);
                    pending.ModifierValue = paths.Count;
                }
                pending.AssetPaths = paths.ToArray();
                EditorUtility.SetDirty(_parameters);
                GUI.changed = true;
            }
            evt.Use();
        }

        private HEU_ParameterModifier PendingRampSnapshot(HEU_ParameterData ramp)
        {
            foreach (var edit in _parameterModifiers)
                if (edit._isRampSnapshot && edit.ParameterIndex == ramp._unityIndex) return edit;
            return null;
        }

        private bool DrawPendingRampNotice(HEU_ParameterData ramp)
        {
            if (PendingRampSnapshot(ramp) == null) return false;
            EditorGUILayout.HelpBox("Keep editing the graph. Recook to apply changes and refresh the point list.", MessageType.Info);
            return true;
        }

        private static bool DrawRampRemoveButton(int count)
        {
            using (new EditorGUI.DisabledScope(count <= 1))
            {
                return GUILayout.Button(new GUIContent("x", count <= 1
                    ? "Houdini requires at least one ramp point." : "Remove point"),
                    GUILayout.Width(25), GUILayout.Height(18));
            }
        }

        private void DrawColorRampParamUICache(HEU_ParameterUICache paramUICache)
        {
            // For a color ramp:
            //	multiparm # instances is the points on ramp (don't show that, but use as # of points)
            //	x , + is on the left side, with ramp color on right
            //	Point No.	: current point ID
            //	Position	: current point's position
            //	Color		: color value
            //	Interpolation: current point interpolation

            HEU_ParameterData parameterData = paramUICache._parameterData;

            // For ramps, the number of instances is the number of points in the ramp
            // Each point can then have a number of parameters.

            using (var vs = new GUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.PrefixLabel(
                    new GUIContent(parameterData._labelName, GetFormattedTooltip(parameterData)));

                // Draw the Gradient and handle changes. Points are drawn after the Gradient.
                // Note that individual points and their properties are only drawn if the Gradient didn't
                // change in this draw call. If it changed, we skip drawing points because the Gradient changes
                // will be overriden by drawing the points.

                string rampInterpolationInfo =
                    "This Gradient only supports Blend (Linear) and Fixed (Constant) interpolation modes!"
                    + "\nChanging the Gradient's interpolation mode will affect all points."
                    + "\nUse the drop-down for each point below to set interpolation individually.";

                GradientMode previousGradientMode = parameterData._gradient.mode;
#if UNITY_2018_3_OR_NEWER
                bool gradientChanged = false;
                if (paramUICache._rampPreviewIncomplete)
                    EditorGUILayout.HelpBox("The graph cannot display all ramp points. Check the positions below and recook.", MessageType.Warning);
                else if (parameterData._parmInfo.instanceCount >= 2)
                {
                    EditorGUI.BeginChangeCheck();
                    paramUICache._secondaryValue.GradientValue =
                        EditorGUILayout.GradientField(paramUICache._secondaryValue.GradientValue, GUILayout.Height(40));
                    gradientChanged = EditorGUI.EndChangeCheck();
                    EditorGUILayout.LabelField(rampInterpolationInfo, GUILayout.Height(50));
                }
                if (gradientChanged)
                {
                    UpdateRampFromGraph(paramUICache, previousGradientMode != parameterData._gradient.mode);
                }
                else if (!DrawPendingRampNotice(parameterData))
                {
                    int numParamsPerPoint = paramUICache._parameterData._parmInfo.instanceLength;

                    HEU_EditorUI.DrawSeparator();

                    // Display the points as a vertical list. Each point is stored in flattened child list.
                    for (int childIndex = 0; childIndex < paramUICache._childrenCache.Count; ++childIndex)
                    {
                        HEU_ParameterUICache childUICache = paramUICache._childrenCache[childIndex];

                        if (childUICache._paramIndexForInstance == 0 && (childIndex > 0))
                        {
                            HEU_EditorUI.DrawHorizontalLine();
                        }

                        GUILayout.BeginHorizontal();
                        if (childUICache._paramIndexForInstance == 0)
                        {
                            // This is the start of a point

                            GUILayout.Space(10);

                            // Draw the add and remove for each point
                            if (DrawRampRemoveButton(parameterData._parmInfo.instanceCount))
                            {
                                AddMultiParmModifierProperty(HEU_ParameterModifier.ModifierAction.MULTIPARM_REMOVE,
                                    parameterData._unityIndex, childUICache._instanceIndex, 1);
                                GUILayout.EndHorizontal();
                                break;
                            }
                            else if (GUILayout.Button("+", GUILayout.Width(25), GUILayout.Height(18)))
                            {
                                // When adding new point, we add command to modifier list, then set the half-way values for the new point

                                float curPos = 0;
                                float nextPos = 0;
                                Color curVal = Color.white;
                                Color nextVal = Color.white;

                                // New point will be added just after current
                                int newPointInstanceIndex = childUICache._instanceIndex + 1;

                                // Get the 2 points that neighbour the new point and use half their values for the new point
                                int pointIndex = childIndex / numParamsPerPoint;
                                if (parameterData._parmInfo.instanceCount == 1)
                                {
                                    GetColorRampPointData(paramUICache, 0, ref curPos, ref curVal);
                                    // Use the midpoint toward the farther endpoint, keeping the same value.
                                    nextPos = curPos <= 0.5f ? 1f : 0f;
                                    nextVal = curVal;
                                    if (nextPos < curPos) newPointInstanceIndex--;
                                }
                                else if ((pointIndex + 1) * numParamsPerPoint < paramUICache._childrenCache.Count)
                                {
                                    GetColorRampPointData(paramUICache, pointIndex, ref curPos, ref curVal);
                                    GetColorRampPointData(paramUICache, pointIndex + 1, ref nextPos, ref nextVal);
                                }
                                else if (childIndex + numParamsPerPoint >= paramUICache._childrenCache.Count)
                                {
                                    // The new point will be added before the last point
                                    newPointInstanceIndex -= 1;

                                    GetColorRampPointData(paramUICache, pointIndex - 1, ref curPos, ref curVal);
                                    GetColorRampPointData(paramUICache, pointIndex, ref nextPos, ref nextVal);
                                }

                                float newPos = (nextPos + curPos) * 0.5f;
                                if (HasRampPosition(paramUICache, newPos))
                                {
                                    HEU_Logger.LogWarning("No free midpoint. Separate the ramp positions before inserting.");
                                    GUILayout.EndHorizontal();
                                    break;
                                }
                                Color newVal = Color.Lerp(curVal, nextVal, 0.5f);

                                var edit = AddMultiParmModifierProperty(HEU_ParameterModifier.ModifierAction.MULTIPARM_INSERT,
                                    parameterData._unityIndex, newPointInstanceIndex, 1);
                                edit._rampValues = new[] { newPos, newVal.r, newVal.g, newVal.b };
                                edit._rampModes = new[] { InheritedRampMode(paramUICache, newPos) };

                                GUILayout.EndHorizontal();
                                break;
                            }

                            DrawParamUICache(childUICache);
                        }
                        else
                        {
                            GUILayout.Space(68);

                            DrawParamUICache(childUICache);
                        }

                        GUILayout.EndHorizontal();
                    }
                }
#else
		HEU_Logger.LogError("Error: The Houdini Plugin requires Unity 2018.4 or newer");
#endif
            }
        }

        private void DrawFloatRampParamUICache(HEU_ParameterUICache paramUICache)
        {
            // For a float ramp:
            //	multiparm # instances is the points on ramp (don't show that, but thats # of points)
            //	x , + is on the left side, with ramp color on right
            //	Point No.	: current point ID (with slider)
            //	Position	: current point's position (with slider)
            //	Value		: float value (with slider 0 to 1)
            //	Interpolation: current point interpolation

            HEU_ParameterData parameterData = paramUICache._parameterData;

            using (var vs = new GUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.PrefixLabel(
                    new GUIContent(parameterData._labelName, GetFormattedTooltip(parameterData)));

                string rampInterpolationInfo =
                    "Approximate preview: Constant, Linear and Free (Catmull-Rom)."
                    + "\nOnly the Right Tangent mode for a point is supported."
                    + "\nUse the drop-down for each point below to set other smooth interpolation modes.";

                bool curveChanged = false;
                if (paramUICache._rampPreviewIncomplete)
                    EditorGUILayout.HelpBox("The graph cannot display all ramp points. Check the positions below and recook.", MessageType.Warning);
                else
                {
                    EditorGUI.BeginChangeCheck();
                    paramUICache._secondaryValue.AnimCurveValue =
                        EditorGUILayout.CurveField(paramUICache._secondaryValue.AnimCurveValue, GUILayout.Height(50));
                    curveChanged = EditorGUI.EndChangeCheck();
                    EditorGUILayout.LabelField(rampInterpolationInfo, GUILayout.Height(50));
                }
                if (curveChanged)
                {
                    UpdateRampFromGraph(paramUICache);
                    return;
                }
                else if (!DrawPendingRampNotice(parameterData))
                {
                    int numParamsPerPoint = paramUICache._parameterData._parmInfo.instanceLength;

                    HEU_EditorUI.DrawSeparator();

                    // Display the points as a vertical list. Each point is stored in flattened child list.
                    for (int childIndex = 0; childIndex < paramUICache._childrenCache.Count; ++childIndex)
                    {
                        HEU_ParameterUICache childUICache = paramUICache._childrenCache[childIndex];

                        if (childUICache._paramIndexForInstance == 0 && (childIndex > 0))
                        {
                            HEU_EditorUI.DrawHorizontalLine();
                        }

                        GUILayout.BeginHorizontal();
                        if (childUICache._paramIndexForInstance == 0)
                        {
                            // This is the start of a point

                            GUILayout.Space(10);

                            // Draw the add and remove for each point
                            if (DrawRampRemoveButton(parameterData._parmInfo.instanceCount))
                            {
                                AddMultiParmModifierProperty(HEU_ParameterModifier.ModifierAction.MULTIPARM_REMOVE,
                                    parameterData._unityIndex, childUICache._instanceIndex, 1);
                                GUILayout.EndHorizontal();
                                break;
                            }
                            else if (GUILayout.Button("+", GUILayout.Width(25), GUILayout.Height(18)))
                            {
                                // When adding new point, we add command to modifier list, then set the half-way values for the new point

                                float curPos = 0;
                                float nextPos = 0;
                                float curVal = 0;
                                float nextVal = 0;

                                // New point will be added just after current
                                int newPointInstanceIndex = childUICache._instanceIndex + 1;

                                // Get the 2 points that neighbour the new point and use half their values for the new point
                                int pointIndex = childIndex / numParamsPerPoint;
                                if (parameterData._parmInfo.instanceCount == 1)
                                {
                                    GetFloatRampPointData(paramUICache, 0, ref curPos, ref curVal);
                                    // Use the midpoint toward the farther endpoint, keeping the same value.
                                    nextPos = curPos <= 0.5f ? 1f : 0f;
                                    nextVal = curVal;
                                    if (nextPos < curPos) newPointInstanceIndex--;
                                }
                                else if ((pointIndex + 1) * numParamsPerPoint < paramUICache._childrenCache.Count)
                                {
                                    GetFloatRampPointData(paramUICache, pointIndex, ref curPos, ref curVal);
                                    GetFloatRampPointData(paramUICache, pointIndex + 1, ref nextPos, ref nextVal);
                                }
                                else if (childIndex + numParamsPerPoint >= paramUICache._childrenCache.Count)
                                {
                                    // The new point will be added before the last point
                                    newPointInstanceIndex -= 1;

                                    GetFloatRampPointData(paramUICache, pointIndex - 1, ref curPos, ref curVal);
                                    GetFloatRampPointData(paramUICache, pointIndex, ref nextPos, ref nextVal);
                                }

                                float newPos = (nextPos + curPos) * 0.5f;
                                if (HasRampPosition(paramUICache, newPos))
                                {
                                    HEU_Logger.LogWarning("No free midpoint. Separate the ramp positions before inserting.");
                                    GUILayout.EndHorizontal();
                                    break;
                                }
                                float newVal = (nextVal + curVal) * 0.5f;

                                var edit = AddMultiParmModifierProperty(HEU_ParameterModifier.ModifierAction.MULTIPARM_INSERT,
                                    parameterData._unityIndex, newPointInstanceIndex, 1);
                                edit._rampValues = new[] { newPos, newVal };
                                edit._rampModes = new[] { InheritedRampMode(paramUICache, newPos) };

                                GUILayout.EndHorizontal();
                                break;
                            }

                            DrawParamUICache(childUICache);
                        }
                        else
                        {
                            GUILayout.Space(68);

                            DrawParamUICache(childUICache);
                        }

                        GUILayout.EndHorizontal();
                    }
                }
            }
        }

        // The numeric rows are authoritative if Unity cannot represent every point.
        // Check at cache construction, never against a live graph being resized.
        private static bool CanPreviewRamp(HEU_ParameterData ramp, List<HEU_ParameterUICache> rows)
        {
            int count = rows.Count / 3;
            if (ramp.IsColorRamp() && count < 2) return true;
            if (ramp.IsColorRamp()
                ? ramp._gradient == null || ramp._gradient.colorKeys.Length != count
                : ramp._animCurve == null || ramp._animCurve.length != count)
                return false;

            var positions = new HashSet<float>();
            for (int i = 0; i < rows.Count; i += 3)
                if (!positions.Add(rows[i]._primaryValue.FloatArrayValue[0])) return false;
            return true;
        }

        // Houdini rows need not be sorted. Find the preceding position in graph
        // order, or the earliest point when inserting before the whole ramp.
        private static int InheritedRampMode(HEU_ParameterUICache cache, float position)
        {
            return InheritedRampMode(PreviousRampPoints(cache, null), position);
        }

        private static int InheritedRampMode(RampPoint[] points, float position)
        {
            int best = 0;
            for (int i = 1; i < points.Length; ++i)
            {
                float time = points[i].Time;
                float bestTime = points[best].Time;
                if (bestTime > position ? time < bestTime : time <= position && time > bestTime)
                    best = i;
            }
            return points[best].Mode;
        }

        private static bool HasRampPosition(HEU_ParameterUICache cache, float position)
        {
            for (int i = 0; i < cache._childrenCache.Count; i += 3)
                if (cache._childrenCache[i]._primaryValue.FloatArrayValue[0] == position) return true;
            return false;
        }

        // While a resize is pending, point identity and interpolation come from
        // the last popup event, not the still-unmodified HAPI point list.
        private struct RampPoint
        {
            public float Time;
            public Color Value;
            public int Mode;
        }

        private static RampPoint[] PreviousRampPoints(HEU_ParameterUICache cache, HEU_ParameterModifier pending)
        {
            bool color = cache._parameterData.IsColorRamp();
            var rows = cache._childrenCache;
            int stride = color ? 4 : 2;
            var points = new RampPoint[pending == null ? rows.Count / 3 : pending._rampModes.Length];
            for (int i = 0; i < points.Length; ++i)
            {
                if (pending == null)
                {
                    points[i].Time = rows[i * 3]._primaryValue.FloatArrayValue[0];
                    var value = rows[i * 3 + 1]._primaryValue;
                    points[i].Value = color ? value.ColorValue : new Color(value.FloatArrayValue[0], 0, 0);
                    points[i].Mode = rows[i * 3 + 2]._primaryValue.IntArrayValue[0];
                }
                else
                {
                    int offset = i * stride;
                    float[] data = pending._rampValues;
                    points[i].Time = data[offset];
                    points[i].Value = color ? new Color(data[offset + 1], data[offset + 2], data[offset + 3])
                        : new Color(data[offset + 1], 0, 0);
                    points[i].Mode = pending._rampModes[i];
                }
            }
            return points;
        }

        // Unity gives us sorted keys, not persistent point IDs. Reserve stationary
        // points before matching moved ones, and never reuse an old row.
        private static int[] MatchRampRows(RampPoint[] points, Keyframe[] keys,
            GradientColorKey[] colors, Dictionary<float, int> original)
        {
            int count = keys != null ? keys.Length : colors.Length;
            int previous = points.Length;
            var matches = new int[count];
            var used = new bool[previous];
            for (int i = 0; i < count; ++i)
            {
                float time = keys != null ? keys[i].time : colors[i].time;
                int index;
                matches[i] = -1;
                if (original.TryGetValue(time, out index) && !used[index])
                {
                    matches[i] = index;
                    used[index] = true;
                }
            }

            // First match horizontal moves by value/RGB, breaking ties by distance.
            // When resizing, don't assign unrelated modes to unmatched new keys.
            for (int pass = 0; pass < (count == previous ? 2 : 1); ++pass)
            {
                for (int i = 0; i < count; ++i)
                {
                    if (matches[i] >= 0) continue;
                    float time = keys != null ? keys[i].time : colors[i].time;
                    int best = -1;
                    double bestDistance = double.PositiveInfinity;
                    for (int j = 0; j < previous; ++j)
                    {
                        if (used[j]) continue;
                        Color value = points[j].Value;
                        double delta;
                        if (keys != null)
                        {
                            double diff = (double)keys[i].value - value.r;
                            delta = diff * diff;
                        }
                        else
                        {
                            Color diff = colors[i].color - value;
                            delta = diff.r * diff.r + diff.g * diff.g + diff.b * diff.b;
                        }
                        if (pass == 0 && delta != 0) continue;
                        double dx = (double)time - points[j].Time;
                        double distance = dx * dx + delta;
                        if (distance < bestDistance)
                        {
                            best = j;
                            bestDistance = distance;
                        }
                    }
                    if (best < 0) continue;
                    matches[i] = best;
                    used[best] = true;
                }
            }
            return matches;
        }

        private void RestoreLastGraph(HEU_ParameterData ramp, HEU_ParameterModifier pending, RampPoint[] points)
        {
            if (pending == null)
            {
                _parameters.RestoreRampPreview(ramp);
                return;
            }

            // Reject an empty or invalid graph without discarding earlier uncooked keys.
            if (ramp.IsColorRamp())
            {
                var keys = new GradientColorKey[points.Length];
                for (int i = 0; i < points.Length; ++i)
                    keys[i] = new GradientColorKey(points[i].Value, points[i].Time);
                ramp._gradient.colorKeys = keys;
            }
            else
            {
                var keys = new Keyframe[points.Length];
                for (int i = 0; i < points.Length; ++i)
                    keys[i] = new Keyframe(points[i].Time, points[i].Value.r);
                ramp._animCurve.keys = keys;
                HEU_HAPIUtility.SetAnimationCurveTangentModes(ramp._animCurve, new List<int>(pending._rampModes));
            }
        }

        private void UpdateRampFromGraph(HEU_ParameterUICache cache, bool gradientModeChanged = false)
        {
            HEU_ParameterData ramp = cache._parameterData;
            bool color = ramp.IsColorRamp();
            Gradient gradient = color ? ramp._gradient : null;
            GradientColorKey[] colors = color ? gradient.colorKeys : null;
            Keyframe[] keys = color ? null : ramp._animCurve.keys;
            int count = color ? colors.Length : keys.Length;
            int nativeCount = ramp._parmInfo.instanceCount;
            var pending = PendingRampSnapshot(ramp);
            var points = PreviousRampPoints(cache, pending);
            int previous = points.Length;
            int stride = color ? 4 : 2;
            var values = new float[count * stride];
            var modes = new int[count];
            var rows = cache._childrenCache;

            // Match unchanged keys for interpolation only. Identity never determines
            // how many rows to remove, even for a paste that moves and deletes keys.
            var original = new Dictionary<float, int>();
            for (int i = 0; i < previous; ++i)
            {
                float time = points[i].Time;
                if (original.ContainsKey(time))
                {
                    RestoreLastGraph(ramp, pending, points);
                    return;
                }
                original.Add(time, i);
            }

            if (count == 0)
            {
                RestoreLastGraph(ramp, pending, points);
                return;
            }

            int[] matches = MatchRampRows(points, keys, colors, original);
            // The native editor provides keys, not an insertion/paste event. Only
            // infer a single insertion when all original positions are still present.
            bool insertion = previous > 0 && count == previous + 1 && !gradientModeChanged;
            if (insertion)
            {
                int retained = 0;
                for (int i = 0; i < count; ++i)
                    if (original.ContainsKey(color ? colors[i].time : keys[i].time)) ++retained;
                insertion = retained == previous;
            }
            for (int i = 0; i < count; ++i)
            {
                int offset = i * stride;
                float time = color ? colors[i].time : keys[i].time;
                if (float.IsNaN(time) || float.IsInfinity(time) || (i > 0 && time <= values[offset - stride]))
                {
                    RestoreLastGraph(ramp, pending, points);
                    return;
                }
                values[offset] = time;
                int oldIndex = matches[i];
                int oldMode = oldIndex < 0 ? -1 : points[oldIndex].Mode;
                if (color)
                {
                    for (int c = 0; c < 3; ++c) values[offset + 1 + c] = colors[i].color[c];
                    modes[i] = !gradientModeChanged && oldMode >= 0 ? oldMode
                        : HEU_HAPIUtility.GradientModeToHoudiniColorRampInterpolation(gradient.mode);
                }
                else
                {
                    values[offset + 1] = keys[i].value;
                    var tangent = AnimationUtility.GetKeyRightTangentMode(ramp._animCurve, i);
                    modes[i] = oldMode >= 0 && HEU_HAPIUtility.HoudiniRampInterpolationToTangentMode(oldMode) == tangent
                        ? oldMode : HEU_HAPIUtility.TangentModeToHoudiniRampInterpolation(tangent);
                }
                if (insertion && oldIndex < 0)
                    modes[i] = InheritedRampMode(points, time);
            }

            // Replace, never append, the operation for this graph. The delta is
            // always relative to Houdini, even after several adds and deletes.
            if (pending != null || count != nativeCount)
            {
                Undo.RecordObject(_parameters, "Resize ramp");
                if (pending != null) _parameterModifiers.Remove(pending);
                EditorUtility.SetDirty(_parameters);
                if (count != nativeCount)
                {
                    int first = ramp._parmInfo.instanceStartOffset + Math.Min(nativeCount, count);
                    var action = count > nativeCount ? HEU_ParameterModifier.ModifierAction.MULTIPARM_INSERT
                        : HEU_ParameterModifier.ModifierAction.MULTIPARM_REMOVE;
                    var modifier = AddMultiParmModifierProperty(action, ramp._unityIndex, first, Math.Abs(count - nativeCount));
                    modifier._isRampSnapshot = true;
                    modifier._rampValues = values;
                    modifier._rampModes = modes;
                    return;
                }
                // Back to the native count: upload as ordinary row changes.
            }

            for (int i = 0; i < count; ++i)
            {
                int row = i * 3;
                rows[row]._primaryValue.FloatArrayValue[0] = values[i * stride];
                if (color) rows[row + 1]._primaryValue.ColorValue = colors[i].color;
                else rows[row + 1]._primaryValue.FloatArrayValue[0] = keys[i].value;
                var interpolation = rows[row + 2];
                interpolation._primaryValue.IntArrayValue[0] = modes[i];
                if (interpolation._parameterData._parmInfo.choiceCount > 0
                    && interpolation._parameterData._parmInfo.scriptType != HAPI_PrmScriptType.HAPI_PRM_SCRIPT_TYPE_BUTTONSTRIP)
                    interpolation._secondaryValue.IntValue = modes[i];
            }
        }

        private HEU_ParameterModifier AddMultiParmModifierProperty(HEU_ParameterModifier.ModifierAction action,
            int unityParamIndex, int instanceIndex, int numInstancesToAdd)
        {
            int newIndex = _parameterModifiers.Count;

            HEU_ParameterModifier parameterModifier = new HEU_ParameterModifier();
            parameterModifier._action = action;
            parameterModifier.ParameterIndex = unityParamIndex;
            parameterModifier.InstanceIndex = instanceIndex;
            parameterModifier.ModifierValue = numInstancesToAdd;

            _parameterModifiers.Insert(newIndex, parameterModifier);

            return parameterModifier;
        }

        private string GetFormattedTooltip(HEU_ParameterData data)
        {
            string tooltip = data._name;
            if (data._help != null && data._help != "")
            {
                tooltip += " " + data._help;
            }

            return tooltip;
        }

        private void GetFloatRampPointData(HEU_ParameterUICache paramUICache, int pointIndex, ref float position,
            ref float value)
        {
            int numParamsPerPoint = paramUICache._parameterData._parmInfo.instanceLength;

            Debug.AssertFormat(numParamsPerPoint == 3,
                "Ramp does not have expected (3) number of parameters per point!");

            int childIndex = pointIndex * numParamsPerPoint;
            if (childIndex >= 0 && childIndex < paramUICache._childrenCache.Count)
            {
                position = paramUICache._childrenCache[childIndex]._parameterData._floatValues[0];
                value = paramUICache._childrenCache[childIndex + 1]._parameterData._floatValues[0];
            }
        }

        private void GetColorRampPointData(HEU_ParameterUICache paramUICache, int pointIndex, ref float position,
            ref Color color)
        {
            int numParamsPerPoint = paramUICache._parameterData._parmInfo.instanceLength;

            Debug.AssertFormat(numParamsPerPoint == 3,
                "Ramp does not have expected (3) number of parameters per point!");

            int childIndex = pointIndex * numParamsPerPoint;
            if (childIndex >= 0 && childIndex < paramUICache._childrenCache.Count)
            {
                position = paramUICache._childrenCache[childIndex]._parameterData._floatValues[0];
                color = paramUICache._childrenCache[childIndex + 1]._parameterData._color;
            }
        }
    }
} // HoudiniEngineUnity