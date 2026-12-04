namespace PunchKioskMobile.Views.Controls
{
    public partial class NumericKeypad : ContentView
    {
        public static readonly BindableProperty TargetEntryProperty =
            BindableProperty.Create(nameof(TargetEntry), typeof(Entry), typeof(NumericKeypad));

        public Entry? TargetEntry
        {
            get => (Entry?)GetValue(TargetEntryProperty);
            set => SetValue(TargetEntryProperty, value);
        }

        public NumericKeypad()
        {
            InitializeComponent();
        }

        private void OnKeyClicked(object sender, EventArgs e)
        {
            if (sender is Button button && TargetEntry != null)
                TargetEntry.Text += button.Text;
        }

        private void OnBackspaceClicked(object sender, EventArgs e)
        {
            if (TargetEntry?.Text?.Length > 0)
                TargetEntry.Text = TargetEntry.Text[..^1];
        }

        private void OnClearClicked(object sender, EventArgs e)
        {
            if (TargetEntry != null)
                TargetEntry.Text = string.Empty;
        }
    }
}
