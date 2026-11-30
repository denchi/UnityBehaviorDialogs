using System;
using System.Collections.Generic;
using Behaviours.Runtime;
using UnityEngine;
using UnityEngine.Timeline;

namespace Behaviours.Dialogs
{
    public interface IDialogContext
    {
        void PlayVoice(AudioClip clip);
        void ShowSubtitle(string text, float duration, Action onDone);
        RuntimeValueCollection GetRuntimeValues();
        void StopVoice();
        void HideSubtitles();
        void ShowInputs(string prompt, List<string> optionsNames, Action<string> onSelect, Action onCancel);
        void TriggerAction(string actionStateName);
        void ChangeState(string actionStateName, bool value);
        void PlayCutscene(TimelineAsset actionCutscene);
    }

    /// <summary>Who says a dialog line. <see cref="Npc"/> (the default) is the dialog's owner.</summary>
    public enum DialogSpeaker
    {
        Npc = 0,
        Player = 1,
        Narrator = 2,
        Custom = 3,
    }

    /// <summary>One subtitle line together with its speaker.</summary>
    public struct DialogLine
    {
        public string text;
        public float duration;
        public DialogSpeaker speaker;

        /// <summary>
        /// Speaker name or string id. Required for <see cref="DialogSpeaker.Custom"/>; for
        /// <see cref="DialogSpeaker.Npc"/> it overrides <see cref="Dialog.speakerName"/>.
        /// </summary>
        public string speakerName;
    }

    /// <summary>
    /// Optional extension of <see cref="IDialogContext"/> for contexts that can show who is speaking.
    /// Talk actions use it when the context implements it and fall back to
    /// <see cref="IDialogContext.ShowSubtitle"/> otherwise.
    /// </summary>
    public interface IDialogSpeakerContext
    {
        void ShowSubtitle(DialogLine line, Action onDone);
    }

    public static class DialogContextExtensions
    {
        public static void ShowLine(this IDialogContext context, DialogLine line, Action onDone)
        {
            if (context is IDialogSpeakerContext speakerContext)
                speakerContext.ShowSubtitle(line, onDone);
            else
                context.ShowSubtitle(line.text, line.duration, onDone);
        }
    }
}
