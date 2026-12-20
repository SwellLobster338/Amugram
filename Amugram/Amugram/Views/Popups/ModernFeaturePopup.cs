using System;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
using Telegram.Td.Api;
using Amugram.Controls;
using Amugram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Views.Popups
{
    // Reusable feature content. Presentation is a normal navigation page or profile tab.
    public class ModernFeaturePopup : UserControl
    {
        internal static FontFamily TextFont => Application.Current.Resources.TryGetValue("ContentControlThemeFontFamily", out var value)
            && value is FontFamily font ? font : new FontFamily("XamlAutoFontFamily");
        private sealed class NavigationContext { public Amugram.Navigation.Services.INavigationService Service; }
        private static readonly ConditionalWeakTable<IProtoService, NavigationContext> Navigation = new ConditionalWeakTable<IProtoService, NavigationContext>();
        public string Title { get; set; }
        public string CloseButtonText { get; set; }
        public event EventHandler Opened;
        public event EventHandler Closed;
        private bool _active;
        internal Action ClosePage;
        public virtual ScrollViewer ScrollViewer => Content as ScrollViewer;
        public virtual bool HasOwnHeader => false;
        public void SetNavigation(Amugram.Navigation.Services.INavigationService navigation)
        {
            if (navigation != null) Navigation.GetValue(Service, key => new NavigationContext()).Service = navigation;
        }
        public Task ShowQueuedAsync(Amugram.Navigation.Services.INavigationService navigation = null)
        {
            if (this is StoryAlbumsPopup) Amugram.Common.MediaTrace.WriteImmediate("feature.show.begin", "view=" + GetType().Name);
            SetNavigation(navigation);
            var target = Navigation.GetValue(Service, key => new NavigationContext()).Service;
            if (target == null) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText226"));
            var task = ModernFeaturePage.ShowAsync(target, this);
            if (this is StoryAlbumsPopup) Amugram.Common.MediaTrace.WriteImmediate("feature.show.navigation-returned", "view=" + GetType().Name);
            return task;
        }
        public void Activate()
        {
            if (_active) return;
            if (this is StoryAlbumsPopup) Amugram.Common.MediaTrace.WriteImmediate("feature.activate.begin", "view=" + GetType().Name);
            _active = true; IsClosed = false; Opened?.Invoke(this, EventArgs.Empty);
            if (this is StoryAlbumsPopup) Amugram.Common.MediaTrace.WriteImmediate("feature.activate.complete", "view=" + GetType().Name);
        }
        public void Deactivate()
        {
            if (!_active) return;
            _active = false; IsClosed = true; Closed?.Invoke(this, EventArgs.Empty);
        }
        public void Hide() { ClosePage?.Invoke(); }
        public virtual bool TryGoBack() => false;
        protected readonly IProtoService Service;
        protected readonly StackPanel Panel = new Amugram.Controls.MobileStackPanel { ItemSpacing = 10 };
        protected readonly TextBlock Status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        protected bool IsClosed;
        private bool _working;

        public ModernFeaturePopup(IProtoService service, string title)
        {
            Service = service; Title = title;
            FontFamily = TextFont;
            CloseButtonText = Strings.Resources.Close;
            Panel.Margin = new Thickness(0, 8, 0, 24);
            Panel.MaxWidth = 640;
            Status.Margin = new Thickness(24, 0, 24, 0);
            Status.FontSize = 12;
            Status.Visibility = Visibility.Collapsed;
            Content = new ScrollViewer { Content = Panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Panel.Children.Add(Status);
            Closed += (s, e) => IsClosed = true;
        }

        protected Button Action(Symbol symbol, string text, Func<Task> action) => Action(text, action, symbol);

        protected Button Action(string text, Func<Task> action, Symbol symbol = Symbol.Forward)
        {
            var button = new BadgeButton
            {
                Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontFamily = TextFont },
                Glyph = ((char)symbol).ToString(),
                Style = Application.Current.Resources["TextGlyphButtonStyle"] as Style,
                MinHeight = 48, HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left
            };
            button.Click += async (s, e) =>
            {
                if (_working || IsClosed) return;
                _working = true; button.IsEnabled = false;
                Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText227");
                try { await action(); if (!IsClosed && Status.Text == Amugram.Services.LocaleService.Current.GetString("Additional.BackportText227")) Status.Text = string.Empty; }
                catch (Exception ex) { if (!IsClosed) { Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText228") + ex.Message; await MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK); } }
                finally { _working = false; button.IsEnabled = true; }
            };
            Panel.Children.Add(button);
            return button;
        }

        protected void Primary(Button button, Symbol symbol)
        {
            button.Style = Application.Current.Resources["AccentButtonStyle"] as Style;
            var text = (button.Content as TextBlock)?.Text ?? button.Content?.ToString();
            button.Content = ActionContent(text, symbol);
            button.Margin = new Thickness(24, 16, 24, 8);
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            button.MinHeight = 48;
        }

        protected void Compact(Button button, Symbol symbol)
        {
            button.Style = Application.Current.Resources["EmptyButtonStyle"] as Style;
            button.Content = new SymbolIcon(symbol);
            button.MinWidth = button.MinHeight = 48;
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            button.VerticalContentAlignment = VerticalAlignment.Center;
        }

        // Group already-created controls without adding another scrolling surface.
        // Remove each child from its old parent before putting it into the section.
        protected void Section(int start, string title, string footer = null)
        {
            var section = new HeaderedControl { Header = title, Footer = footer, Padding = new Thickness(0, 8, 0, 0) };
            while (Panel.Children.Count > start)
            {
                var child = Panel.Children[start];
                Panel.Children.RemoveAt(start);
                if (child is FrameworkElement element && !(child is Button))
                    element.Margin = new Thickness(12, 8, 12, 8);
                if (child is ComboBox combo)
                {
                    combo.Style = Application.Current.Resources["PlainComboBoxStyle"] as Style;
                    combo.HorizontalAlignment = HorizontalAlignment.Stretch; combo.MinHeight = 44;
                }
                if (child is CheckBox check)
                {
                    check.MinHeight = 44; check.HorizontalAlignment = HorizontalAlignment.Stretch;
                    if (check.Content is string label) check.Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap };
                }
                section.Items.Add(child);
            }
            Panel.Children.Add(section);
        }

        internal static Grid ActionContent(string text, Symbol symbol = Symbol.Forward)
        {
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.Children.Add(new SymbolIcon(symbol) { Width = 24, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center });
            var label = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, FontFamily = TextFont };
            Grid.SetColumn(label, 1); row.Children.Add(label);
            return row;
        }

        protected async Task<BaseObject> Request(Function function)
        {
            var result = await Service.SendAsync(function);
            if (result is Error error) throw new InvalidOperationException(error.Message);
            return result;
        }

        protected TextBox Field(string label, string value = "", bool multiline = false)
        {
            var box = new TextBox { Header = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap }, Text = value ?? string.Empty, AcceptsReturn = multiline,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(24, 6, 24, 6), MinHeight = 44 };
            Panel.Children.Add(box);
            return box;
        }
    }
}
