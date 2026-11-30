using Behaviours;
using Behaviours.Dialogs;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using ValueType = Behaviours.ValueType;

[CustomEditor(typeof(Dialog))]
public class DialogInspector : Editor
{
    readonly Dictionary<int, bool> _dialogOptionFoldouts = new Dictionary<int, bool>();
    readonly Dictionary<string, bool> _inputOptionFoldouts = new Dictionary<string, bool>();

    public override void OnInspectorGUI()
    {
        //base.OnInspectorGUI();

        var dialog = target as Dialog;

        EditorGUI.BeginChangeCheck();
        var newSpeakerName = EditorGUILayout.TextField(
            new GUIContent("Speaker Name", "Name or string id shown for Npc lines that don't set their own."),
            dialog.speakerName);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(dialog, "Changed dialog speaker name");
            dialog.speakerName = newSpeakerName;
            EditorUtility.SetDirty(dialog);
        }

        ValueGUI.DrawLayerValues("Vars", dialog);

        List<string> values = new List<string>();
        foreach (Value val in dialog.values)
        {
            values.Add(val.name);
        }

        var idxToDelete = -1;
        var idxToDuplicate = -1;
        for (var i = 0; i < dialog.options.Count; i++)
        {
            var option = dialog.options[i];
            EditorGUILayout.Space(8);
            EditorGUILayout.BeginVertical();
            {
                // Option Header
                EditorGUILayout.BeginHorizontal();
                var isExpanded = GetDialogOptionFoldout(i);
                isExpanded = EditorGUILayout.Foldout(isExpanded, $"Option {i + 1}", true);
                _dialogOptionFoldouts[i] = isExpanded;
                GUILayout.FlexibleSpace();
                EditorGUILayout.LabelField($"{option.conditions.Count} conditions / {option.actions.Count} actions", EditorStyles.miniLabel, GUILayout.MaxWidth(180));
                if (GUILayout.Button("Duplicate", GUILayout.Width(80)))
                {
                    idxToDuplicate = i;
                }
                if (GUILayout.Button("Remove Option", GUILayout.Width(120)))
                {
                    idxToDelete = i;
                }
                EditorGUILayout.EndHorizontal();

                // Option Body
                if (isExpanded)
                {
                    EditorGUILayout.Space(4);
                    DrawOption(i, dialog, values);
                }
            }
            EditorGUILayout.EndVertical();
        }

        if (idxToDelete != -1)
        {
            Dialog.Editor.RemoveOption(idxToDelete, dialog);
            RemoveDialogOptionFoldoutState(idxToDelete);
        }
        else if (idxToDuplicate != -1)
        {
            var newIndex = idxToDuplicate + 1;
            Dialog.Editor.DuplicateOption(idxToDuplicate, dialog);
            InsertDialogOptionFoldoutState(newIndex, true);
        }

        DrawAddOption(dialog);
        
        EditorGUILayout.Space(5);
        
        EditorGUILayout.Space(15);
        DrawJsonExportImport(dialog);
    }

    void DrawAddOption(Dialog dialog)
    {
        if (GUILayout.Button("Add option"))
        {
            Dialog.Editor.CreateOption(dialog);
        }
    }

    void DrawAddOptionAction(Dialog dialog, DialogOption option)
    {
        if (GUILayout.Button("Add action"))
        {
            var menu = new GenericMenu();
            var actionTypes = GetAvailableActionTypes();

            if (actionTypes.Count == 0)
            {
                menu.AddDisabledItem(new GUIContent("No actions found"));
            }
            else
            {
                foreach (var actionType in actionTypes)
                {
                    var actionTypeCopy = actionType;
                    var menuLabel = $"Add {GetActionDisplayName(actionTypeCopy)}";
                    menu.AddItem(new GUIContent(menuLabel), false, () => { Dialog.Editor.CreateAction(actionTypeCopy, dialog, option); });
                }
            }

            menu.ShowAsContext();
        }
    }

    List<Type> GetAvailableActionTypes()
    {
        // TypeCache includes project scripts in Assets and package assemblies.
        return TypeCache.GetTypesDerivedFrom<DialogActionBase>()
            .Where(type => type != null && !type.IsAbstract && !type.IsGenericTypeDefinition)
            .OrderBy(GetActionDisplayName)
            .ToList();
    }

    string GetActionDisplayName(Type actionType)
    {
        if (actionType == typeof(DialogActionTalk)) return "Talk Action";
        if (actionType == typeof(DialogActionTalkMultiple)) return "Talk Action (Multi)";
        if (actionType == typeof(DialogActionSet)) return "Set Action";
        if (actionType == typeof(DialogAddInputAction)) return "Input Action";

        var name = actionType.Name;
        const string prefix = "DialogAction";
        if (name.StartsWith(prefix))
        {
            name = name.Substring(prefix.Length);
        }

        return string.IsNullOrEmpty(name) ? actionType.Name : ObjectNames.NicifyVariableName(name);
    }

    void DrawAddOptionCondition(Dialog dialog, DialogOption option)
    {
        if (GUILayout.Button("Add condition"))
        {
            Dialog.Editor.CreateCondition(dialog, option);
        }
    }

    bool DrawOption(int idx, Dialog dialog, List<string> values)
    {
        var option = dialog.options[idx];

        // Outline for Conditions block
        EditorGUILayout.BeginVertical();
        {
            EditorGUILayout.LabelField("Conditions", EditorStyles.boldLabel);
            var idxToDelete = -1;
            for (var i = 0; i < option.conditions.Count; i++)
            {
                var condition = option.conditions[i];
                if (!DrawCondition(i, condition, dialog, values))
                {
                    idxToDelete = i;
                }
            }
            if (idxToDelete != -1)
            {
                Dialog.Editor.RemoveCondition(dialog, option, idxToDelete);
            }

            DrawAddOptionCondition(dialog, option);
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(4);

        // Outline for Actions block
        EditorGUILayout.BeginVertical();
        {
            EditorGUILayout.BeginVertical();
            {
                EditorGUILayout.LabelField("Actions", EditorStyles.boldLabel);

                var idxToDelete = -1;
                for (var i = 0; i < option.actions.Count; i++)
                {
                    var action = option.actions[i];
                    switch (action)
                    {
                        case DialogActionTalk talk:
                        {
                            if (!DrawActionTalk(i, talk, dialog))
                            {
                                idxToDelete = i;
                            }

                            break;
                        }
                        case DialogActionTalkMultiple talkMultiple:
                        {
                            if (!DrawActionTalkMultiple(i, talkMultiple, dialog))
                            {
                                idxToDelete = i;
                            }

                            break;
                        }
                        case DialogActionSet set:
                        {
                            if (!DrawActionSet(i, set, dialog, values))
                            {
                                idxToDelete = i;
                            }

                            break;
                        }
                        // Add support for DialogAddInputAction
                        case DialogAddInputAction inputAction:
                        {
                            if (!DrawActionInput(i, inputAction, dialog))
                            {
                                idxToDelete = i;
                            }
                            break;
                        }
                        default:
                            if (!DrawActionGeneric(i, action))
                            {
                                idxToDelete = i;
                            }
                            break;
                    }
                }

                if (idxToDelete != -1)
                {
                    Dialog.Editor.RemoveAction(dialog, option, idxToDelete);
                }

                DrawAddOptionAction(dialog, option);
            }
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndVertical();

        return true;
    }

    bool DrawCondition(int idx, Condition condition, Dialog dialog, List<string> values)
    {
        bool didNotDelete = true;

        EditorGUILayout.BeginHorizontal();
        {
            EditorGUILayout.PrefixLabel("Condition " + idx.ToString());
            ValueGUI.BeginBackColor(Color.yellow);
            {
                EditorGUI.BeginChangeCheck();
                int newIndex = EditorGUILayout.Popup(dialog.values.IndexOf(condition.value), values.ToArray());
                if (EditorGUI.EndChangeCheck())
                {
                    condition.value = dialog.values[newIndex];
                    EditorUtility.SetDirty(condition);
                }
            }
            ValueGUI.EndBackColor();

            EditorGUI.BeginChangeCheck();
            condition.operation = (Operation)EditorGUILayout.EnumPopup(condition.operation, GUILayout.Width(100));
            if (EditorGUI.EndChangeCheck())
            {
                EditorUtility.SetDirty(condition);
            }

            if (condition.value)
            {
                EditorGUI.BeginChangeCheck();

                const int w = 40;
                switch (condition.value.type)
                {
                    case ValueType.Integer:
                        {
                            condition.iConstant = EditorGUILayout.IntField(condition.iConstant, GUILayout.Width(w));
                        }
                        break;

                    case ValueType.Float:
                        {
                            condition.fConstant = EditorGUILayout.FloatField(condition.fConstant, GUILayout.Width(w));
                        }
                        break;

                    case ValueType.Bool:
                        {
                            condition.bConstant = EditorGUILayout.Toggle(condition.bConstant, GUILayout.Width(w));
                        }
                        break;

                    case ValueType.String:
                        {
                            condition.sConstant = GUILayout.TextField(condition.sConstant, GUILayout.Width(w));
                        }
                        break;
                }

                if (EditorGUI.EndChangeCheck())
                {
                    EditorUtility.SetDirty(condition);
                }
            }

            if (GUILayout.Button("-", GUILayout.Width(20)))
            {
                didNotDelete = false;
            }
        }

        EditorGUILayout.EndHorizontal();

        return didNotDelete;
    }

    bool DrawActionGeneric(int idx, DialogActionBase action)
    {
        bool didNotDelete = true;

        EditorGUILayout.BeginVertical(GUI.skin.box);
        {
            EditorGUILayout.BeginHorizontal();
            {
                EditorGUILayout.PrefixLabel(GetActionDisplayName(action.GetType()), EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("-", GUILayout.Width(20)))
                {
                    didNotDelete = false;
                }
            }
            EditorGUILayout.EndHorizontal();

            var serializedAction = new SerializedObject(action);
            serializedAction.Update();

            var iterator = serializedAction.GetIterator();
            bool enterChildren = true;
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (iterator.propertyPath == "m_Script")
                {
                    continue;
                }

                EditorGUILayout.PropertyField(iterator, true);
            }

            if (serializedAction.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(action);
            }
        }
        EditorGUILayout.EndVertical();

        return didNotDelete;
    }

    static void DrawSpeaker(Object undoTarget, ref DialogSpeaker speaker, ref string speakerName)
    {
        EditorGUILayout.BeginHorizontal();
        {
            EditorGUI.BeginChangeCheck();
            var newSpeaker = (DialogSpeaker)EditorGUILayout.EnumPopup("Speaker", speaker);
            var showName = newSpeaker == DialogSpeaker.Custom || newSpeaker == DialogSpeaker.Npc;
            var newName = showName
                ? EditorGUILayout.TextField(speakerName ?? "", GUILayout.MinWidth(80))
                : speakerName;
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(undoTarget, "Changed line speaker");
                speaker = newSpeaker;
                speakerName = newName;
                EditorUtility.SetDirty(undoTarget);
            }
        }
        EditorGUILayout.EndHorizontal();
    }

    bool DrawActionTalk(int idx, DialogActionTalk action, Dialog dialog)
    {
        bool didNotDelete = true;

        EditorGUILayout.BeginVertical(GUI.skin.box);
        {
            EditorGUILayout.BeginHorizontal();
            {
                EditorGUILayout.PrefixLabel("Talk", EditorStyles.boldLabel);

                EditorGUI.BeginChangeCheck();
                float newDuration = EditorGUILayout.FloatField(action.duration);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(action, "Changed action duration");
                    action.duration = newDuration;
                    EditorUtility.SetDirty(action);
                }

                EditorGUI.BeginChangeCheck();
                AudioClip newClip = (AudioClip)EditorGUILayout.ObjectField(action.audioClip, typeof(AudioClip), true);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(action, "Changed action clip");
                    action.audioClip = newClip;
                    EditorUtility.SetDirty(action);
                }

                if (GUILayout.Button("-", GUILayout.Width(20)))
                {
                    didNotDelete = false;
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            {
                EditorGUILayout.PrefixLabel("Text");

                EditorGUI.BeginChangeCheck();
                string newText = EditorGUILayout.TextArea(action.text);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(action, "Changed action text");
                    action.text = newText;
                    EditorUtility.SetDirty(action);
                }
            }
            EditorGUILayout.EndHorizontal();

            DrawSpeaker(action, ref action.speaker, ref action.speakerName);
        }
        EditorGUILayout.EndVertical();

        return didNotDelete;
    }
    
    bool DrawActionTalkMultiple(int idx, DialogActionTalkMultiple action, Dialog dialog)
    {
        bool didNotDelete = true;

        EditorGUILayout.BeginVertical(GUI.skin.box);
        {
            EditorGUILayout.BeginHorizontal();
            {
                EditorGUILayout.PrefixLabel("Talk Multiple", EditorStyles.boldLabel);

                // if (!action.audioClip)
                // {
                //     EditorGUI.BeginChangeCheck();
                //     var newDuration = EditorGUILayout.FloatField(action.duration);
                //     if (EditorGUI.EndChangeCheck())
                //     {
                //         Undo.RecordObject(action, "Changed action duration");
                //         action.duration = newDuration;
                //         EditorUtility.SetDirty(action);
                //     }
                // }

                EditorGUI.BeginChangeCheck();
                AudioClip newClip = (AudioClip)EditorGUILayout.ObjectField(action.audioClip, typeof(AudioClip), true);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(action, "Changed action clip");
                    action.audioClip = newClip;
                    EditorUtility.SetDirty(action);
                }

                if (GUILayout.Button("-", GUILayout.Width(20)))
                {
                    didNotDelete = false;
                }
            }
            EditorGUILayout.EndHorizontal();

            if (action.entries != null)
            {
                DialogActionTalkMultiple.TextRange entryToDelete = null;
                float timeStart = 0; 
                foreach (var entry in action.entries)
                {
                    EditorGUILayout.BeginVertical(GUI.skin.box);
                    {
                        GUILayout.BeginHorizontal();
                        {
                            EditorGUILayout.PrefixLabel("Text");

                            EditorGUI.BeginChangeCheck();
                            var newDuration = EditorGUILayout.FloatField(entry.duration);
                            if (EditorGUI.EndChangeCheck())
                            {
                                Undo.RecordObject(action, "Changed action duration");
                                entry.duration = newDuration;
                                EditorUtility.SetDirty(action);
                            }

                            // TODO: Add a way to set the start time of the entry
                            // GUI.enabled = action.audioClip;
                            // if (GUILayout.Button("P", EditorStyles.miniButton))
                            // {
                            //     var startSample = (int)(timeStart * action.audioClip.frequency);
                            //     
                            //     PublicAudioUtil.StopAllClips();
                            //     PublicAudioUtil.PlayClip(action.audioClip, startSample);
                            //     EditorDelayedCall.Schedule(PublicAudioUtil.StopAllClips, entry.duration);
                            // }
                            // GUI.enabled = true;
                            
                            if (GUILayout.Button("-", EditorStyles.miniButton))
                            {
                                entryToDelete = entry;
                            }
                        }
                        GUILayout.EndHorizontal();

                        EditorGUI.BeginChangeCheck();
                        string newText = EditorGUILayout.TextField(entry.text);
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(action, "Changed action text");
                            entry.text = newText;
                            EditorUtility.SetDirty(action);
                        }

                        DrawSpeaker(action, ref entry.speaker, ref entry.speakerName);
                    }
                    EditorGUILayout.EndVertical();

                    timeStart += entry.duration;
                }

                if (entryToDelete != null)
                {
                    Undo.RecordObject(action, "Removed entry");
                    action.entries.Remove(entryToDelete);
                    EditorUtility.SetDirty(action);
                }
            }

            if (GUILayout.Button("Add Text Entry"))
            {
                Undo.RecordObject(action, "Changed action text");
                var entry = new DialogActionTalkMultiple.TextRange();
                entry.duration = 1;
                if (action.entries == null)
                {
                    action.entries = new List<DialogActionTalkMultiple.TextRange>();
                }
                action.entries.Add(entry);
                EditorUtility.SetDirty(action);
            }
        }
        EditorGUILayout.EndVertical();

        return didNotDelete;
    }

    bool DrawActionSet(int idx, DialogActionSet action, Dialog dialog, List<string> values)
    {
        bool didNotDelete = true;

        EditorGUILayout.BeginVertical(GUI.skin.box);
        {
            EditorGUILayout.BeginHorizontal();
            {
                EditorGUILayout.PrefixLabel("Set", EditorStyles.boldLabel);

                ValueGUI.BeginBackColor(Color.yellow);
                {
                    EditorGUI.BeginChangeCheck();
                    int newIndex = EditorGUILayout.Popup(values.IndexOf(action.varName), values.ToArray());
                    if (EditorGUI.EndChangeCheck())
                    {
                        action.varName = values[newIndex];
                        EditorUtility.SetDirty(action);
                    }
                }
                ValueGUI.EndBackColor();

                var value = dialog.findValue(action.varName);
                if (value != null)
                {
                    const int w = 40;

                    EditorGUI.BeginChangeCheck();

                    switch (value.type)
                    {
                        case ValueType.Integer:
                            {
                                action.iConstant = EditorGUILayout.IntField(action.iConstant, GUILayout.Width(w));
                            }
                            break;

                        case ValueType.Float:
                            {
                                action.fConstant = EditorGUILayout.FloatField(action.fConstant, GUILayout.Width(w));
                            }
                            break;

                        case ValueType.Bool:
                            {
                                action.bConstant = EditorGUILayout.Toggle(action.bConstant, GUILayout.Width(w));
                            }
                            break;

                        case ValueType.String:
                            {
                                action.sConstant = GUILayout.TextField(action.sConstant, GUILayout.Width(w));
                            }
                            break;
                    }

                    if (EditorGUI.EndChangeCheck())
                    {
                        EditorUtility.SetDirty(action);
                    }
                }

                if (GUILayout.Button("-", GUILayout.Width(20)))
                {
                    didNotDelete = false;
                }
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndVertical();

        return didNotDelete;
    }

    // Add inspector UI for DialogAddInputAction
    bool DrawActionInput(int idx, DialogAddInputAction action, Dialog dialog)
    {
        bool didNotDelete = true;

        EditorGUILayout.BeginVertical();
        {
            EditorGUILayout.BeginHorizontal();
            {
                //EditorGUILayout.PrefixLabel("Input", EditorStyles.boldLabel);

                EditorGUI.BeginChangeCheck();
                string newPrompt = EditorGUILayout.TextField("Prompt", action.prompt);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(action, "Changed input prompt");
                    action.prompt = newPrompt;
                    EditorUtility.SetDirty(action);
                }

                if (GUILayout.Button("-", GUILayout.Width(20)))
                {
                    didNotDelete = false;
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.LabelField("Action Options", EditorStyles.boldLabel);
            
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.BeginVertical();
            EditorGUILayout.Space(10);
            EditorGUILayout.EndVertical();
            
            EditorGUILayout.BeginVertical();

            if (action.options == null)
                action.options = new List<DialogAddInputAction.InputOption>();

            int optionToDelete = -1;
            for (int i = 0; i < action.options.Count; i++)
            {
                var opt = action.options[i];
                var foldoutKey = GetInputOptionFoldoutKey(action, i);
                var isExpanded = GetInputOptionFoldout(foldoutKey);
                EditorGUILayout.BeginVertical();
                {
                    EditorGUILayout.BeginHorizontal();
                    {
                        isExpanded = EditorGUILayout.Foldout(isExpanded, $"Action Option {i + 1}", true);
                        _inputOptionFoldouts[foldoutKey] = isExpanded;
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("-", GUILayout.Width(20)))
                        {
                            optionToDelete = i;
                        }
                    }
                    EditorGUILayout.EndHorizontal();

                    if (!isExpanded)
                    {
                        EditorGUILayout.LabelField(string.IsNullOrEmpty(opt.text) ? "(empty)" : opt.text, EditorStyles.miniLabel);
                    }
                    else
                    {
                        EditorGUI.BeginChangeCheck();
                        string newText = EditorGUILayout.TextField("Text", opt.text);
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(action, "Changed input option text");
                            opt.text = newText;
                            EditorUtility.SetDirty(action);
                        }

                        EditorGUILayout.LabelField("Actions", EditorStyles.miniBoldLabel);

                        if (opt.actions == null)
                            opt.actions = new List<DialogAddInputAction.InputOptionAction>();

                        int actionToDelete = -1;
                        for (int j = 0; j < opt.actions.Count; j++)
                        {
                            var optAction = opt.actions[j];
                            EditorGUILayout.BeginHorizontal();
                            {
                                EditorGUI.BeginChangeCheck();
                                var newType = (DialogAddInputAction.InputOptionActionType)EditorGUILayout.EnumPopup(optAction.type, GUILayout.Width(100));
                                if (EditorGUI.EndChangeCheck())
                                {
                                    Undo.RecordObject(action, "Changed input option action type");
                                    optAction.type = newType;
                                    EditorUtility.SetDirty(action);
                                }

                                switch (optAction.type)
                                {
                                    case DialogAddInputAction.InputOptionActionType.ChangeValue:
                                        EditorGUI.BeginChangeCheck();
                                        string newVar = EditorGUILayout.TextField(GUIContent.none, optAction.varName);
                                        if (EditorGUI.EndChangeCheck())
                                        {
                                            Undo.RecordObject(action, "Changed input option action varName");
                                            optAction.varName = newVar;
                                            EditorUtility.SetDirty(action);
                                        }
                                        break;
                                    case DialogAddInputAction.InputOptionActionType.TriggerAction:
                                        EditorGUI.BeginChangeCheck();
                                        string newState = EditorGUILayout.TextField(GUIContent.none, optAction.stateName);
                                        if (EditorGUI.EndChangeCheck())
                                        {
                                            Undo.RecordObject(action, "Changed input option action stateName");
                                            optAction.stateName = newState;
                                            EditorUtility.SetDirty(action);
                                        }
                                        break;
                                    case DialogAddInputAction.InputOptionActionType.ChangeState:
                                        EditorGUI.BeginChangeCheck();
                                        string newStateVar = EditorGUILayout.TextField(GUIContent.none, optAction.stateName);
                                        bool newStateValue = EditorGUILayout.Toggle(optAction.stateValue, GUILayout.Width(18));
                                        if (EditorGUI.EndChangeCheck())
                                        {
                                            Undo.RecordObject(action, "Changed input option action state");
                                            optAction.stateName = newStateVar;
                                            optAction.stateValue = newStateValue;
                                            EditorUtility.SetDirty(action);
                                        }
                                        break;
                                    case DialogAddInputAction.InputOptionActionType.Cutscene:
                                        EditorGUI.BeginChangeCheck();
                                        var newCutscene = (UnityEngine.Timeline.TimelineAsset)EditorGUILayout.ObjectField(optAction.cutscene, typeof(UnityEngine.Timeline.TimelineAsset), false);
                                        if (EditorGUI.EndChangeCheck())
                                        {
                                            Undo.RecordObject(action, "Changed input option action cutscene");
                                            optAction.cutscene = newCutscene;
                                            EditorUtility.SetDirty(action);
                                        }
                                        break;
                                }

                                if (GUILayout.Button("-", GUILayout.Width(20)))
                                {
                                    actionToDelete = j;
                                }
                            }
                            EditorGUILayout.EndHorizontal();
                        }
                        if (actionToDelete != -1)
                        {
                            Undo.RecordObject(action, "Removed input option action");
                            opt.actions.RemoveAt(actionToDelete);
                            EditorUtility.SetDirty(action);
                        }

                        if (GUILayout.Button("Add Action"))
                        {
                            Undo.RecordObject(action, "Added input option action");
                            opt.actions.Add(new DialogAddInputAction.InputOptionAction());
                            EditorUtility.SetDirty(action);
                        }
                    }
                }
                EditorGUILayout.EndVertical();
            }
            if (optionToDelete != -1)
            {
                Undo.RecordObject(action, "Removed input option");
                action.options.RemoveAt(optionToDelete);
                RemoveInputOptionFoldoutState(action, optionToDelete);
                EditorUtility.SetDirty(action);
            }

            if (GUILayout.Button("Add Option"))
            {
                Undo.RecordObject(action, "Added input option");
                action.options.Add(new DialogAddInputAction.InputOption());
                EditorUtility.SetDirty(action);
            }
            
            EditorGUILayout.EndVertical();
            
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndVertical();

        return didNotDelete;
    }

    bool GetDialogOptionFoldout(int index)
    {
        if (_dialogOptionFoldouts.TryGetValue(index, out var isExpanded))
        {
            return isExpanded;
        }

        _dialogOptionFoldouts[index] = true;
        return true;
    }

    void RemoveDialogOptionFoldoutState(int removedIndex)
    {
        _dialogOptionFoldouts.Remove(removedIndex);

        var keysToShift = _dialogOptionFoldouts.Keys
            .Where(key => key > removedIndex)
            .OrderBy(key => key)
            .ToList();

        foreach (var key in keysToShift)
        {
            var state = _dialogOptionFoldouts[key];
            _dialogOptionFoldouts.Remove(key);
            _dialogOptionFoldouts[key - 1] = state;
        }
    }

    void InsertDialogOptionFoldoutState(int insertedIndex, bool initialState)
    {
        var keysToShift = _dialogOptionFoldouts.Keys
            .Where(key => key >= insertedIndex)
            .OrderByDescending(key => key)
            .ToList();

        foreach (var key in keysToShift)
        {
            var state = _dialogOptionFoldouts[key];
            _dialogOptionFoldouts.Remove(key);
            _dialogOptionFoldouts[key + 1] = state;
        }

        _dialogOptionFoldouts[insertedIndex] = initialState;
    }

    string GetInputOptionFoldoutKey(DialogAddInputAction action, int optionIndex)
    {
        return $"{action.GetInstanceID()}:{optionIndex}";
    }

    bool GetInputOptionFoldout(string key)
    {
        if (_inputOptionFoldouts.TryGetValue(key, out var isExpanded))
        {
            return isExpanded;
        }

        _inputOptionFoldouts[key] = true;
        return true;
    }

    void RemoveInputOptionFoldoutState(DialogAddInputAction action, int removedIndex)
    {
        var actionId = action.GetInstanceID().ToString();
        var prefix = $"{actionId}:";
        var keys = _inputOptionFoldouts.Keys
            .Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
            .ToList();

        _inputOptionFoldouts.Remove($"{actionId}:{removedIndex}");

        foreach (var key in keys)
        {
            if (!TryGetInputOptionIndex(key, prefix, out var index) || index <= removedIndex)
            {
                continue;
            }

            var state = _inputOptionFoldouts[key];
            _inputOptionFoldouts.Remove(key);
            _inputOptionFoldouts[$"{actionId}:{index - 1}"] = state;
        }
    }

    bool TryGetInputOptionIndex(string key, string prefix, out int index)
    {
        index = -1;
        if (key.Length <= prefix.Length)
        {
            return false;
        }

        var indexPart = key.Substring(prefix.Length);
        return int.TryParse(indexPart, out index);
    }

    void DrawJsonExportImport(Dialog dialog)
    {
        EditorGUILayout.BeginVertical(GUI.skin.box);
        {
            EditorGUILayout.LabelField("JSON Export/Import", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Export dialog to JSON file or import from JSON to replace current content.", MessageType.Info);
            
            EditorGUILayout.BeginHorizontal();
            {
                if (GUILayout.Button("Export to JSON"))
                {
                    ExportDialogToJson(dialog);
                }
                
                if (GUILayout.Button("Import from JSON (Replace)"))
                {
                    ImportAndReplaceDialog(dialog);
                }
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndVertical();
    }

    void ExportDialogToJson(Dialog dialog)
    {
        var path = EditorUtility.SaveFilePanel(
            "Export Dialog to JSON",
            UnityEngine.Application.dataPath,
            dialog.name + ".json",
            "json"
        );

        if (!string.IsNullOrEmpty(path))
        {
            Behaviours.Dialogs.DialogJsonExporter.SaveToFile(dialog, path);
            EditorUtility.DisplayDialog("Export Complete", 
                $"Dialog '{dialog.name}' has been exported to:\n{path}", "OK");
        }
    }

    void ImportAndReplaceDialog(Dialog dialog)
    {
        var confirmed = EditorUtility.DisplayDialog(
            "Import from JSON",
            "This will replace ALL current dialog content with data from the JSON file. This action cannot be undone.\n\nAre you sure you want to continue?",
            "Import & Replace", "Cancel"
        );

        if (!confirmed) return;

        var path = EditorUtility.OpenFilePanel(
            "Import Dialog from JSON",
            UnityEngine.Application.dataPath,
            "json"
        );

        if (!string.IsNullOrEmpty(path))
        {
            var importedDialog = Behaviours.Dialogs.DialogJsonExporter.LoadFromFile(path);
            if (importedDialog != null)
            {
                // Record undo for the replacement
                Undo.RecordObject(dialog, "Import Dialog from JSON");
                
                // Clear existing content
                ClearDialogContent(dialog);
                
                // Copy imported data
                dialog.name = importedDialog.name;
                dialog.enabled = importedDialog.enabled;
                
                // Copy values
                if (importedDialog.values != null)
                {
                    dialog.values = new List<Value>();
                    foreach (var value in importedDialog.values)
                    {
                        var newValue = Object.Instantiate(value);
                        AssetDatabase.AddObjectToAsset(newValue, dialog);
                        dialog.values.Add(newValue);
                    }
                }
                
                // Copy options
                if (importedDialog.options != null)
                {
                    dialog.options = new List<DialogOption>();
                    foreach (var option in importedDialog.options)
                    {
                        var newOption = new DialogOption { dialog = dialog };
                        
                        // Copy conditions
                        newOption.conditions = new List<Condition>();
                        foreach (var condition in option.conditions)
                        {
                            var newCondition = Object.Instantiate(condition);
                            // Re-link the value reference
                            if (condition.value != null)
                            {
                                var valueName = condition.value.name;
                                newCondition.value = dialog.values.Find(v => v.name == valueName);
                            }
                            AssetDatabase.AddObjectToAsset(newCondition, dialog);
                            newOption.conditions.Add(newCondition);
                        }
                        
                        // Copy actions
                        newOption.actions = new List<DialogActionBase>();
                        foreach (var action in option.actions)
                        {
                            var newAction = Object.Instantiate(action);
                            AssetDatabase.AddObjectToAsset(newAction, dialog);
                            newOption.actions.Add(newAction);
                        }
                        
                        dialog.options.Add(newOption);
                    }
                }

                EditorUtility.SetDirty(dialog);
                AssetDatabase.SaveAssets();
                
                // Clean up temporary imported dialog
                Object.DestroyImmediate(importedDialog);
                
                EditorUtility.DisplayDialog("Import Complete", 
                    "Dialog content has been successfully imported and replaced.", "OK");
            }
            else
            {
                EditorUtility.DisplayDialog("Import Failed", 
                    "Failed to import dialog from JSON file. Please check the console for errors.", "OK");
            }
        }
    }

    void ClearDialogContent(Dialog dialog)
    {
        // Clear and destroy existing sub-assets
        if (dialog.values != null)
        {
            foreach (var value in dialog.values)
            {
                if (value != null)
                    Object.DestroyImmediate(value, true);
            }
            dialog.values.Clear();
        }

        if (dialog.options != null)
        {
            foreach (var option in dialog.options)
            {
                if (option?.conditions != null)
                {
                    foreach (var condition in option.conditions)
                    {
                        if (condition != null)
                            Object.DestroyImmediate(condition, true);
                    }
                }

                if (option?.actions != null)
                {
                    foreach (var action in option.actions)
                    {
                        if (action != null)
                            Object.DestroyImmediate(action, true);
                    }
                }
            }
            dialog.options.Clear();
        }
    }
}
