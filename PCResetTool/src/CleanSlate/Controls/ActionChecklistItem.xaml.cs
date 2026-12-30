using System.Windows;
using System.Windows.Controls;
using CleanSlate.Actions;

namespace CleanSlate.Controls;

public partial class ActionChecklistItem : UserControl
{
    public static readonly DependencyProperty ActionProperty = DependencyProperty.Register(
        nameof(Action),
        typeof(IResetAction),
        typeof(ActionChecklistItem),
        new PropertyMetadata(null, OnActionChanged));

    public static readonly DependencyProperty IsCheckedProperty = DependencyProperty.Register(
        nameof(IsChecked),
        typeof(bool),
        typeof(ActionChecklistItem),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnIsCheckedChanged));

    public ActionChecklistItem()
    {
        InitializeComponent();
    }

    public IResetAction? Action
    {
        get => (IResetAction?)GetValue(ActionProperty);
        set => SetValue(ActionProperty, value);
    }

    public bool IsChecked
    {
        get => (bool)GetValue(IsCheckedProperty);
        set => SetValue(IsCheckedProperty, value);
    }

    public event EventHandler? CheckedChanged;

    private static void OnActionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var item = (ActionChecklistItem)d;
        var action = e.NewValue as IResetAction;

        if (action is null)
        {
            item.RestartBadge.Visibility = Visibility.Collapsed;
            item.ToolTip = null;
            return;
        }

        item.RestartBadge.Visibility = action.RequiresRestart ? Visibility.Visible : Visibility.Collapsed;
        item.ToolTip = action.RequiresRestart
            ? action.Description + Environment.NewLine + Environment.NewLine + "Requires a restart to fully apply."
            : action.Description;
    }

    private static void OnIsCheckedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((ActionChecklistItem)d).CheckedChanged?.Invoke(d, EventArgs.Empty);
    }
}
