using CleanSlate.Actions;
using Wpf.Ui.Controls;

namespace CleanSlate.Controls;

public partial class ConfirmDialog : FluentWindow
{
    public ConfirmDialog(IReadOnlyList<IResetAction> actions)
    {
        InitializeComponent();
        PopulateBody(actions);

        Loaded += (_, _) => CancelButton.Focus();
    }

    private void PopulateBody(IReadOnlyList<IResetAction> actions)
    {
        Body.AppendLine($"You are about to execute {actions.Count} action(s) on this PC:", LogTone.Normal, bold: true);
        Body.AppendSpacer();

        foreach (var action in actions)
        {
            Body.AppendLine("• " + action.DisplayName);
        }

        Body.AppendSpacer();
        Body.AppendWarning("Some actions need a restart to fully apply.");

        var restartActions = actions
            .Where(action => action.RequiresRestart)
            .Select(action => action.DisplayName)
            .ToList();

        if (restartActions.Count > 0)
        {
            Body.AppendLine($"Restart required for: {string.Join(", ", restartActions)}", LogTone.Warning);
        }

        if (actions.Any(action => action.Id == "browser-data"))
        {
            Body.AppendWarning("Close all browsers first if browser cleanup is selected.");
        }

        Body.AppendWarning("Changes are immediate and are not automatically rolled back.");
        Body.AppendSpacer();
        Body.AppendLine("Press Enter or Esc to cancel. Choose \"Yes, execute\" only when you are sure.", LogTone.Muted);
    }

    private void ExecuteButton_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
