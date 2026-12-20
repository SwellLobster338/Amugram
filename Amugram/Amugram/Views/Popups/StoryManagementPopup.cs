using System;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Popups
{
    public sealed class StoryManagementPopup : ModernFeaturePopup
    {
        public StoryManagementPopup(IProtoService service, Story story) : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText340"))
        {
            var section = Panel.Children.Count;
            if (story.CanBeEdited)
            {
                var caption = Field(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText143"), story.Caption?.Text, true);
                Action(Symbol.Save, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText341"), async () =>
                {
                    await Request(new EditStory(story.PosterChatId, story.Id, null, null,
                        caption.Text == story.Caption?.Text ? story.Caption : ModernMessageHelper.Text(caption.Text)));
                    Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText018");
                });
            }
            if (Panel.Children.Count > section) { Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText143")); section = Panel.Children.Count; }
            if (story.CanSetPrivacySettings)
            {
                var privacy = new ComboBox { Items = { Amugram.Services.LocaleService.Current.GetString("Additional.BackportText145"), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText049"), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText146"), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText342") }, SelectedIndex = 3 };
                Panel.Children.Add(privacy);
                Action(Symbol.Save, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText343"), async () =>
                {
                    StoryPrivacySettings selected = story.PrivacySettings;
                    if (privacy.SelectedIndex == 0) selected = story.PrivacySettings as StoryPrivacySettingsEveryone ?? new StoryPrivacySettingsEveryone(new long[0]);
                    if (privacy.SelectedIndex == 1) selected = story.PrivacySettings as StoryPrivacySettingsContacts ?? new StoryPrivacySettingsContacts(new long[0]);
                    if (privacy.SelectedIndex == 2) selected = new StoryPrivacySettingsCloseFriends();
                    await Request(new SetStoryPrivacySettings(story.Id, selected)); Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText018");
                });
            }
            if (Panel.Children.Count > section) { Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText344")); section = Panel.Children.Count; }
            if (story.CanBeDeleted)
            {
                var delete = new CheckBox { Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText345") }; Panel.Children.Add(delete);
                Action(Symbol.Delete, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText266"), async () =>
                {
                    if (delete.IsChecked != true) return;
                    await Request(new DeleteStory(story.PosterChatId, story.Id)); Hide();
                });
            }
            if (Panel.Children.Count > section) Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText346"));
        }
    }
}
