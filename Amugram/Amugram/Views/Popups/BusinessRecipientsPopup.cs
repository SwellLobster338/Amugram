using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Popups
{
    public sealed class BusinessRecipientsPopup : ModernFeaturePopup
    {
        private readonly HashSet<long> _selected;
        private readonly StackPanel _results = new Amugram.Controls.MobileStackPanel { ItemSpacing = 8 };
        private int _generation;
        public long[] Result { get; private set; }
        public BusinessRecipientsPopup(IProtoService service, string title, IEnumerable<long> selected) : base(service, title)
        {
            _selected = new HashSet<long>(selected ?? new long[0]);
            var section = Panel.Children.Count;
            var search = Field(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText000"));
            var chosen = new TextBlock { TextWrapping = TextWrapping.Wrap }; Panel.Children.Add(chosen);
            System.Action refresh = () => chosen.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText001") + _selected.Count + "\n" + string.Join(", ", _selected.Select(id => Service.GetChat(id)?.Title ?? id.ToString()));
            refresh();
            Action(Symbol.Find, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText002"), async () =>
            {
                var generation = ++_generation;
                var chats = await Request(new SearchChats(search.Text.Trim(), null, 40)) as Telegram.Td.Api.Chats;
                if (IsClosed || generation != _generation) return;
                _results.Children.Clear();
                foreach (var id in chats?.ChatIds ?? new long[0])
                {
                    var chat = Service.GetChat(id);
                    if (!(chat?.Type is ChatTypePrivate)) continue;
                    var option = new CheckBox { Content = chat.Title, IsChecked = _selected.Contains(id), MinHeight = 48 };
                    option.Checked += (s, e) => { _selected.Add(id); refresh(); };
                    option.Unchecked += (s, e) => { _selected.Remove(id); refresh(); };
                    _results.Children.Add(option);
                }
                if (_results.Children.Count == 0) Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText003");
            });
            Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText004")); section = Panel.Children.Count;
            Panel.Children.Add(_results);
            foreach (var id in _selected.ToArray())
            {
                var option = new CheckBox { Content = Service.GetChat(id)?.Title ?? id.ToString(), IsChecked = true, MinHeight = 48 };
                option.Checked += (s, e) => { _selected.Add(id); refresh(); };
                option.Unchecked += (s, e) => { _selected.Remove(id); refresh(); };
                _results.Children.Add(option);
            }
            Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText005"));
            Primary(Action(Symbol.Accept, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText006"), () => { Result = _selected.ToArray(); Hide(); return Task.CompletedTask; }), Symbol.Accept);
            Closed += (s, e) => ++_generation;
        }
    }
}
