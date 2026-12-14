using KumikoUI.Core.Data;

namespace KumikoUI.Core.Editing;

// Paging (#345): the edited row leaves the view with its page, so an open edit is committed first; a value that is
// refused keeps the page.
public partial class EditSession
{
    private void OnPageChanging(object? sender, KumikoPageChangingEventArgs e)
    {
        if (e.Cancel || !_isEditing || _editDataSource == null) return;
        if (!CommitEdit(_editDataSource)) e.Cancel = true;
    }
}
