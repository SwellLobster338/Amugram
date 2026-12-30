$ErrorActionPreference = 'Stop'
$repo = Resolve-Path (Join-Path $PSScriptRoot '../..')
$base = [IO.File]::ReadAllText((Join-Path $repo 'Amugram/Views/Popups/ModernFeaturePopup.cs'))
$page = [IO.File]::ReadAllText((Join-Path $repo 'Amugram/Views/ModernFeaturePage.cs'))
$stubs = @'
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
namespace Telegram.Td.Api {
 public class BaseObject {} public class Function {} public class Error:BaseObject {public string Message;}
}
namespace Amugram.Services {public class LocaleService{public static LocaleService Current=new LocaleService();public string GetString(string key)=>key;}
 public interface IProtoService {Task<Telegram.Td.Api.BaseObject> SendAsync(Telegram.Td.Api.Function function);}
}
namespace Amugram.Common {public class HandledRoutedEventArgs {public bool Handled;} public static class MediaTrace {public static void Write(string stage,string detail){} public static void WriteImmediate(string stage,string detail){}}}
namespace Amugram.Navigation {public interface INavigablePage {void OnBackRequested(Amugram.Common.HandledRoutedEventArgs args);}}
namespace Windows.UI.Xaml.Media {public class Brush {} public class FontFamily {public FontFamily(){} public FontFamily(string name){}}}
namespace Windows.UI.Xaml {
 public class UIElement {public Visibility Visibility;public Windows.UI.Xaml.Media.FontFamily FontFamily;} public enum Visibility {Visible,Collapsed} public class FrameworkElement:UIElement {public object Parent;public Thickness Margin;public double Width,MaxWidth,MinHeight,MinWidth;public VerticalAlignment VerticalAlignment;public HorizontalAlignment HorizontalAlignment;} public class Style {}
 public struct Thickness {public Thickness(double v){} public Thickness(double a,double b,double c,double d){}}
 public enum HorizontalAlignment {Left,Stretch,Center} public enum VerticalAlignment {Center} public enum TextWrapping {Wrap}
 public class Application {
  public static Application Current = new Application();
  public Dictionary<string,object> Resources = new Dictionary<string,object>{{"AppBackgroundBrush",new Media.Brush()},{"ApplicationPageBackgroundThemeBrush",new Media.Brush()},{"PageBackgroundDarkBrush",new Media.Brush()},{"TextGlyphButtonStyle",new Style()},{"AccentButtonStyle",new Style()},{"PlainComboBoxStyle",new Style()},{"ContentControlThemeFontFamily",new Media.FontFamily()}};
 }
}
namespace Windows.UI.Xaml.Navigation {public enum NavigationMode{New,Back}public class NavigationEventArgs {public object Parameter;public NavigationMode NavigationMode;}}
namespace Amugram.Views.Desktop {public interface IDesktopFeatureView {Windows.UI.Xaml.UIElement HeaderAction {get;}}}
namespace Windows.UI.Xaml.Controls {
 using Windows.UI.Xaml;
 public class UserControl:FrameworkElement {public object Content;}
 public class ContentControl:UserControl {}
 public class Panel:FrameworkElement {public List<UIElement> Children=new List<UIElement>();}
 public class StackPanel:Panel {public Orientation Orientation;}
 public enum Orientation {Horizontal} public enum ScrollBarVisibility {Auto}
 public class ScrollViewer:UserControl {public ScrollBarVisibility VerticalScrollBarVisibility;}
 public class TextBlock:FrameworkElement {public string Text;public TextWrapping TextWrapping;public double FontSize;}
 public class TextBox:FrameworkElement {public object Header;public string Text;public bool AcceptsReturn;public TextWrapping TextWrapping;}
 public enum Symbol {Forward}
 public class SymbolIcon:FrameworkElement {public SymbolIcon(Symbol symbol){}}
 public class Button:UserControl {
  public HorizontalAlignment HorizontalContentAlignment;public VerticalAlignment VerticalContentAlignment;public Style Style;public bool IsEnabled=true;
  public event EventHandler Click; public void Press(){Click?.Invoke(this,EventArgs.Empty);}
 }
 public class ComboBox:Button {} public class CheckBox:Button {} public class Grid:StackPanel {public List<ColumnDefinition> ColumnDefinitions=new List<ColumnDefinition>();public static void SetColumn(UIElement element,int value){}} public class ColumnDefinition {public GridLength Width;} public struct GridLength {public static GridLength Auto;} public class Frame {
  public Amugram.Views.HostedPage Current;public bool CanGoBack=true;
  public void GoBack(){var old=Current;Current=null;old?.Leave();}
 }
}
namespace Amugram.Controls {
 public class MobileStackPanel:Windows.UI.Xaml.Controls.StackPanel {public int ItemSpacing;}
 public static class MessagePopup {public static Task ShowAsync(string text,string title,string button){return Task.CompletedTask;}} public class BadgeButton:Windows.UI.Xaml.Controls.Button {public string Glyph;} public class HeaderedControl:Windows.UI.Xaml.Controls.UserControl {public string Header,Footer;public Windows.UI.Xaml.Thickness Padding;public List<object> Items=new List<object>();} public class ContentPageHeader:Windows.UI.Xaml.Controls.UserControl {}
}
namespace Amugram.Views.Popups {public class StoryAlbumsPopup:ModernFeaturePopup {public StoryAlbumsPopup(Amugram.Services.IProtoService service):base(service,"Stories") {}}}
namespace Amugram.Views {
 public sealed partial class ModernFeaturePage {private void InitializeComponent(){}}
 public class HostedPage:Windows.UI.Xaml.Controls.UserControl {
  public Windows.UI.Xaml.UIElement Header;public Windows.UI.Xaml.Media.Brush Background;
  public Windows.UI.Xaml.Controls.Frame Frame;
  protected virtual void OnNavigatedTo(Windows.UI.Xaml.Navigation.NavigationEventArgs e){}
  protected virtual void OnNavigatedFrom(Windows.UI.Xaml.Navigation.NavigationEventArgs e){}
  public void Enter(object parameter){OnNavigatedTo(new Windows.UI.Xaml.Navigation.NavigationEventArgs{Parameter=parameter});}
  public void Leave(){OnNavigatedFrom(new Windows.UI.Xaml.Navigation.NavigationEventArgs{NavigationMode=Windows.UI.Xaml.Navigation.NavigationMode.Back});}
  public void Cover(){OnNavigatedFrom(new Windows.UI.Xaml.Navigation.NavigationEventArgs{NavigationMode=Windows.UI.Xaml.Navigation.NavigationMode.New});}
 }
}
namespace Amugram.Navigation.Services {
 public interface INavigationService {bool Navigate(Type page,object parameter);}
}
namespace Strings {public static class Resources {public static string Close="Close",OK="OK";}}
'@
$checks = @'
public class FeatureNavigationProbe {
 class Service:Amugram.Services.IProtoService {
  public Task<Telegram.Td.Api.BaseObject> SendAsync(Telegram.Td.Api.Function f){return Task.FromResult(new Telegram.Td.Api.BaseObject());}
 }
 class Navigation:Amugram.Navigation.Services.INavigationService {
  public bool Accept=true;public Windows.UI.Xaml.Controls.Frame Frame=new Windows.UI.Xaml.Controls.Frame();
  public bool Navigate(Type type,object parameter){
   if(!Accept)return false;
   var page=(Amugram.Views.HostedPage)Activator.CreateInstance(type);if(page.Header==null)throw new Exception("Header unavailable at Frame.Navigated");page.Frame=Frame;Frame.Current=page;page.Enter(parameter);return true;
  }
 }
 class View:Amugram.Views.Popups.ModernFeaturePopup {
  public int Opens,Closes;public bool IsInactive=>IsClosed;
  public bool OwnHeader;public override bool HasOwnHeader=>OwnHeader;public View(Service service):base(service,"Feature") {Opened+=(s,e)=>Opens++;Closed+=(s,e)=>Closes++;} public void VerifySections(){int start=Panel.Children.Count;var field=Field("Name","Draft");var button=Action("Action",()=>Task.CompletedTask);Section(start,"Section");var group=(Amugram.Controls.HeaderedControl)Panel.Children[start];if(group.Items.Count!=2||group.Items[0]!=field||group.Items[1]!=button||Panel.Children.Contains(field)||Panel.Children.Contains(button))throw new Exception("Section reparent/order failed");field.Text="Changed";if(((Windows.UI.Xaml.Controls.TextBox)group.Items[0]).Text!="Changed")throw new Exception("Section lost live field");}
 }
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 static int PendingCount(){return ((System.Collections.IDictionary)typeof(Amugram.Views.ModernFeaturePage).GetField("Pending",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).GetValue(null)).Count;}
 public static void Run(){
  var fonts=Windows.UI.Xaml.Application.Current.Resources;var originalFont=fonts["ContentControlThemeFontFamily"];fonts.Remove("ContentControlThemeFontFamily");if(new View(new Service()).FontFamily==null)throw new Exception("Missing system-font fallback");fonts["ContentControlThemeFontFamily"]=originalFont;var service=new Service();var view=new View(service);view.VerifySections();
  view.Activate();view.Activate();Check(view.Opens==1,"duplicate activation");
  view.Deactivate();view.Deactivate();Check(view.Closes==1&&view.IsInactive,"duplicate close or live inactive view");
  view.Activate();Check(view.Opens==2&&!view.IsInactive,"tab cannot reactivate");view.Deactivate();
  var nav=new Navigation();var task=view.ShowQueuedAsync(nav);
  Check(!task.IsCompleted&&nav.Frame.Current.Content==view&&view.Opens==3,"page activation/presentation");
  Check(nav.Frame.Current.Header!=null&&nav.Frame.Current.Header.Visibility==Windows.UI.Xaml.Visibility.Visible&&PendingCount()==1,"header/missing registered view");
  var parentPage=nav.Frame.Current;var parentKey=typeof(Amugram.Views.ModernFeaturePage).GetField("_key",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(parentPage);
  parentPage.Cover();Check(!task.IsCompleted&&PendingCount()==1&&view.IsInactive,"covering parent completed or discarded it");
  parentPage.Enter(parentKey);Check(parentPage.Content==view&&!view.IsInactive,"parent not restored from back stack");
  view.Hide();Check(task.IsCompleted&&view.IsInactive&&PendingCount()==0,"back leaks view or unfinished caller");
  var nested=new View(service){OwnHeader=true};var child=nested.ShowQueuedAsync();
  Check(!child.IsCompleted&&nav.Frame.Current.Content==nested,"nested navigation lost context");
  Check(nav.Frame.Current.Header.Visibility==Windows.UI.Xaml.Visibility.Collapsed,"source editor retains a duplicate navigation header");
  nav.Frame.GoBack();Check(child.IsCompleted&&nested.Closes==1&&PendingCount()==0,"hardware back lifecycle");
  nav.Accept=false;
  try{new View(service).ShowQueuedAsync(nav);throw new Exception("navigation failure ignored");}
  catch(InvalidOperationException){}
  Check(PendingCount()==0,"failed navigation retains view");
  try{new View(new Service()).ShowQueuedAsync();throw new Exception("account inherited other navigation");}
  catch(InvalidOperationException){}
 }
}
'@
# Compile the actual feature base and navigation page against a small UI/navigation surface.
$imports = ([regex]::Matches($stubs + "`n" + $base + "`n" + $page, '(?m)^using [^\r\n]+;') | ForEach-Object Value | Select-Object -Unique) -join "`n"
$stubs = [regex]::Replace($stubs, '(?m)^using [^\r\n]+;', '')
$base = [regex]::Replace($base, '(?m)^using [^\r\n]+;', '')
$page = [regex]::Replace($page, '(?m)^using [^\r\n]+;', '')
Add-Type -TypeDefinition ($imports + "`n" + $stubs + "`n" + $base + "`n" + $page + "`n" + $checks) -WarningAction SilentlyContinue
[FeatureNavigationProbe]::Run()
Write-Output 'PASS: feature/tab activation, page presentation, nested navigation, back cleanup, navigation failure, account isolation'
