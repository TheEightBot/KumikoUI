namespace KumikoUI.Core.Models;

/// <summary>How a <see cref="KumikoValueRule"/> compares a cell's value with the rule's <see cref="KumikoValueRule.Value"/> (#369).</summary>
public enum KumikoRuleOperator
{
    /// <summary>The value equals <see cref="KumikoValueRule.Value"/>.</summary>
    Equal,

    /// <summary>The value differs from <see cref="KumikoValueRule.Value"/>.</summary>
    NotEqual,

    /// <summary>The value is less than <see cref="KumikoValueRule.Value"/>.</summary>
    Less,

    /// <summary>The value is less than or equal to <see cref="KumikoValueRule.Value"/>.</summary>
    LessOrEqual,

    /// <summary>The value is greater than <see cref="KumikoValueRule.Value"/>.</summary>
    Greater,

    /// <summary>The value is greater than or equal to <see cref="KumikoValueRule.Value"/>.</summary>
    GreaterOrEqual,

    /// <summary>The value is from <see cref="KumikoValueRule.Value"/> to <see cref="KumikoValueRule.Value2"/>, both included.</summary>
    Between,

    /// <summary>The cell's text contains <see cref="KumikoValueRule.Value"/> (culture-aware, ignoring case).</summary>
    Contains,

    /// <summary>The cell's text starts with <see cref="KumikoValueRule.Value"/> (culture-aware, ignoring case).</summary>
    StartsWith,

    /// <summary>The cell's text ends with <see cref="KumikoValueRule.Value"/> (culture-aware, ignoring case).</summary>
    EndsWith,

    /// <summary>The value is null, or text that is empty or white space.</summary>
    IsBlank,

    /// <summary>The value is not null and not empty or white-space text.</summary>
    IsNotBlank
}
