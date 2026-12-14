namespace KumikoUI.Core.Input;

/// <summary>What happens to a change of many cells when some of the new values are not valid.</summary>
public enum KumikoPasteErrorBehavior
{
    /// <summary>Nothing is written when any value is refused; the first refused cell shows why. The default.</summary>
    AbortAll,

    /// <summary>The valid values are written and the refused cells keep theirs.</summary>
    SkipInvalid,
}
