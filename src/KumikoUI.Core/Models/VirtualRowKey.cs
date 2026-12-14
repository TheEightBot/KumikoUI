namespace KumikoUI.Core.Models;

/// <summary>
/// The row key of a row that is not loaded (#360), by position: the current cell can rest on it. The generation makes a key
/// from before a query change match nothing.
/// </summary>
internal sealed record VirtualRowKey(int Row, int Generation);
