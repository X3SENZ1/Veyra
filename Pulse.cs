using System.Net.NetworkInformation;
using System.Windows.Media.Animation;
using System.Collections.Generic;
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace Pulse {
partial class Panel {
    public Window W;
    Cloud cloud;
    bool motion=true,editMotion,closingPrefs;
    bool Moving{get{return motion&&W.IsLoaded&&W.IsVisible&&W.WindowState!=WindowState.Minimized;}}
    void Animate(){
        if(editing||page!="Home"||!Moving)ReleaseParticles();
        bool sample=editing&&!closingPrefs&&Find<StackPanel>("PaneLook").Visibility==Visibility.Visible;
        bool visible=W.IsLoaded&&W.IsVisible&&W.WindowState!=WindowState.Minimized;
        if(cloud!=null)cloud.Play(visible&&look.Shape!=3&&(editing?sample&&editMotion:motion&&page=="Home"),(W.IsActive||Find<Image>("Cloud").IsMouseOver)&&!sample);
    }
    static DoubleAnimation Tween(double from,double to,int duration){
        return new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(duration)){
            EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
        };
    }
    void Enter(FrameworkElement element,double offset,int duration){
        if(!Moving)return;
        var transform=new TranslateTransform();
        element.RenderTransform=transform;
        transform.BeginAnimation(TranslateTransform.YProperty,Tween(offset,0,duration));
        element.BeginAnimation(UIElement.OpacityProperty,Tween(.1,1,duration));
    }
    void PressEffect(Button button){
        if(!Moving||button==null||!button.IsEnabled)return;
        var t=new ScaleTransform();
        button.RenderTransformOrigin=new Point(.5,.5);
        button.RenderTransform=t;
        var pulse=Tween(1,.96,82);pulse.AutoReverse=true;
        t.BeginAnimation(ScaleTransform.ScaleXProperty,pulse);
        t.BeginAnimation(ScaleTransform.ScaleYProperty,pulse);
    }
    static string Track(string s){return String.Join(" ",s.ToUpperInvariant().ToCharArray().Select(c=>c.ToString()));}
    string statusLabel="";
    void Status(string label){
        var state=Text("VState");
        if(statusLabel==label)return;
        statusLabel=label;
        state.Inlines.Clear();
        if(label.StartsWith("VPN ")){
            var run=new System.Windows.Documents.Run("VPN ");
            run.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty,"Art");
            state.Inlines.Add(run);
            state.Inlines.Add(new System.Windows.Documents.Run(label.Substring(4)));
        }else state.Text=label;
    }
    T Find<T>(string id)where T:class{return W.FindName(id) as T;}
    Button Btn(string id){return Find<Button>(id);}
    TextBlock Text(string id){return Find<TextBlock>(id);}
    PasswordBox Url{get{return Find<PasswordBox>("Url");}}
    ListBox List{get{return Find<ListBox>("Servers");}}
    Subscription sub=new Subscription(),draft;
    Profiles profiles=new Profiles(),shown;
    Forms.NotifyIcon tray;
    TextBox Search{get{return Find<TextBox>("Search");}}
    string page="Home";
    bool busy,loading,z,t,v,hadVpn,up,external,previewMode;
    bool useTray=true,speed=true;
    string prefFile=Path.Combine(Path.GetDirectoryName(Subscription.FileName),"interface.txt");
    readonly Stopwatch clock=new Stopwatch();
    readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
    DateTime until;
    string notice="";
    static Brush Color(string value){return (Brush)new BrushConverter().ConvertFromString(value);}
    static Visibility ShowIf(bool value){return value?Visibility.Visible:Visibility.Collapsed;}
    void Tag(string id,bool state){
        var button=Btn(id);
        string value=state?"on":"off";
        if((string)button.Tag==value)return;
        bool slide=button.Tag!=null&&Moving&&button.IsVisible;
        button.Tag=value;
        if(!slide||button.Template==null)return;
        var dot=button.Template.FindName("dot",button) as FrameworkElement;
        if(dot==null)return;
        var shift=new TranslateTransform();
        dot.RenderTransform=shift;
        shift.BeginAnimation(TranslateTransform.XProperty,Tween(state?-18:18,0,180));
    }
    public Panel(bool preview){
        previewMode=preview;
        using(var resource=typeof(Panel).Assembly.GetManifestResourceStream("Panel.xaml"))W=(Window)XamlReader.Load(resource,new ParserContext{BaseUri=new Uri(Engine.Root)});
        cloud=new Cloud(Find<Image>("Cloud"));
        WireParticles();
        W.Loaded+=(s,e)=>{Animate();Enter(Find<Grid>("Main"),12,280);};
        W.Activated+=(s,e)=>Animate();W.Deactivated+=(s,e)=>Animate();
        W.Closed+=(s,e)=>{StopChecks();cloud.Play(false,false);};
        W.AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>PressEffect(e.OriginalSource as Button)),true);
        W.IsVisibleChanged+=(s,e)=>Animate();W.StateChanged+=(s,e)=>Animate();
        double scale=Math.Min(1.0,Math.Min((SystemParameters.WorkArea.Height-12)/W.Height,(SystemParameters.WorkArea.Width-12)/W.Width));
        if(scale<1){W.Height*=scale;W.Width*=scale;((FrameworkElement)W.Content).LayoutTransform=new ScaleTransform(scale,scale);}
        Find<Grid>("Header").MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed)W.DragMove();};
        Btn("Min").Click+=(s,e)=>W.WindowState=WindowState.Minimized;
        Btn("Hide").Click+=(s,e)=>{if(useTray)W.Hide();else W.Close();};
        Btn("Exit").Click+=(s,e)=>W.Close();
        Btn("Dismiss").Click+=(s,e)=>{until=DateTime.MinValue;DrawNotice();};
        foreach(string name in new[]{"Home","Locations","Prefs"})Btn(name).Click+=(s,e)=>Navigate(name);
        Btn("Edit").Click+=(s,e)=>{Navigate("Locations");Find<Border>("SubscriptionEditor").Visibility=Visibility.Visible;if(!v)Url.Focus();};
        Btn("Server").Click+=(s,e)=>Navigate("Locations");
        Btn("Clear").Click+=(s,e)=>{Search.Text="";Search.Focus();};
        Search.TextChanged+=(s,e)=>Filter(List.SelectedItem as Profile);
        WireSettings();SetupLook();
        Url.PasswordChanged+=(s,e)=>{Text("Placeholder").Visibility=Url.Password.Length>0?Visibility.Hidden:Visibility.Visible;EnableActions();};
        Btn("Paste").Click+=(s,e)=>{
            try{Url.Password=Clipboard.GetText().Trim();Url.Focus();}catch{Feedback("Буфер обмена недоступен. Попробуй Ctrl+V.",true);}
        };
        Btn("Fetch").Click+=async(s,e)=>await Fetch();
        Btn("RefreshSub").Click+=async(s,e)=>await Fetch(true);
        Btn("CheckAll").Click+=(s,e)=>StartChecks();
        Btn("Apply").Click+=(s,e)=>Apply();
        List.AddHandler(Button.ClickEvent,new RoutedEventHandler(RowAction));
        List.SelectionChanged+=(s,e)=>EnableActions();
        List.MouseDoubleClick+=(s,e)=>{
            for(var parent=e.OriginalSource as Visual;parent!=null&&parent!=List;parent=VisualTreeHelper.GetParent(parent) as Visual)
                if(parent is Button)return;
            if(ItemsControl.ContainerFromElement(List,e.OriginalSource as DependencyObject)!=null&&Btn("Apply").IsEnabled)Apply();
        };
        W.PreviewKeyDown+=(s,e)=>{
            if(editing){
                if(closingPrefs){e.Handled=true;return;}
                if(e.Key==Key.Escape){e.Handled=true;CloseSettings();}
                else if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;CommitSettings();}
                return;
            }
            if(e.Key==Key.Escape){if(Search.Text!=""&&page=="Locations")Search.Text="";else Navigate("Home");}
            if(e.Key==Key.Enter&&page=="Locations"&&!loading){
                if(Url.IsKeyboardFocused&&Btn("Fetch").IsEnabled)Btn("Fetch").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                else if((List.IsKeyboardFocusWithin||Search.IsKeyboardFocused)&&Btn("Apply").IsEnabled)Apply();
            }
            if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control&&!busy&&!loading){Navigate("Locations");Search.Focus();Search.SelectAll();}
        };
        Btn("Vpn").Click+=async(s,e)=>{
            if(!v&&profiles.Items.Count==0){Navigate("Locations");Url.Focus();return;}
            if(!v&&external){Tell("Сначала отключи другой VPN.");return;}
            await Run("Vpn",v?(Action)Engine.StopVpn:Engine.StartVpn);
        };
        Btn("ZButton").Click+=async(s,e)=>{bool start=!z;await Run("ZButton",()=>Engine.ToggleZap(start));};
        Btn("TButton").Click+=async(s,e)=>{bool start=!t;await Run("TButton",()=>Engine.ToggleTg(start));};
        if(preview){external=true;Render();Navigate("Home");return;}
        Engine.LoadChoice();
        try{LoadOptions();}catch{Tell("Не удалось прочитать настройки окна.");}
        try{
            sub=Subscription.Load();profiles=Profiles.Parse(sub.Body);
            if(sub.Index>=profiles.Items.Count||sub.Index<0)sub.Index=0;
        }catch{sub=new Subscription();Tell("Не удалось прочитать подписку. Добавь ссылку заново.");}
        tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(typeof(Entry).Assembly.Location),Text="Veyra VPN",Visible=true};
        tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Show();};
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("Открыть Veyra VPN",null,(s,e)=>Show());
        menu.Items.Add("Выход",null,(s,e)=>W.Close());
        tray.ContextMenuStrip=menu;
        W.Closing+=(s,e)=>{
            if(busy||loading){e.Cancel=true;Show();Tell("Дождись завершения операции.");return;}
            if(Engine.Alive){
                if(MessageBox.Show("При выходе VPN отключится. Закрыть Veyra VPN?","Veyra VPN",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes){e.Cancel=true;return;}
                try{Engine.StopVpn();}catch{e.Cancel=true;Show();Tell("Дождись отключения VPN.");return;}
            }
            tray.Visible=false;tray.Dispose();timer.Stop();
        };
        timer.Tick+=async(s,e)=>await PollAsync();timer.Start();
        Refresh();Navigate("Home");
    }
    bool editing,graphs=true,editTray,editSpeed,editGraphs;
    string editVersion;
    static readonly string[] sections={"General","Look","Connection","Zap","Telegram","About"};
    static readonly string[] titles={"Общие","Оформление","Подключение","Zapret","TGWSProxy","О программе"};
    IInputElement previousFocus;
    void WireSettings(){
        foreach(string key in sections)Btn("Tab"+key).Click+=(s,e)=>SelectPane(key);
        Find<Border>("ModalHeader").MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed)W.DragMove();};
        Btn("ClosePrefs").Click+=(s,e)=>CloseSettings();
        Btn("CancelPrefs").Click+=(s,e)=>CloseSettings();
        Btn("SavePrefs").Click+=(s,e)=>CommitSettings();
        Btn("TrayOpt").Click+=(s,e)=>{editTray=!editTray;DrawSettings();};
        Btn("SpeedOpt").Click+=(s,e)=>{editSpeed=!editSpeed;DrawSettings();};
        Btn("PointerOpt").Click+=(s,e)=>{look.Passive=!look.Passive;DrawSettings();};
        Btn("MotionOpt").Click+=(s,e)=>{editMotion=!editMotion;DrawSettings();UpdateLookMotion();};
        Btn("GraphOpt").Click+=(s,e)=>{if(editSpeed)editGraphs=!editGraphs;DrawSettings();};
        Btn("ZOld").Click+=(s,e)=>{if(!z){editVersion="1.10.4";DrawSettings();}};
        Btn("ZNew").Click+=(s,e)=>{if(!z){editVersion="2.0.0";DrawSettings();}};
    }
    public void OpenAppearance(){
        OpenSettings();
        if(editing)SelectPane("Look");
    }
    public void OpenSettings(){
        if(editing||busy||loading)return;
        previousFocus=Keyboard.FocusedElement;
        editing=true;Animate();editTray=useTray;editSpeed=speed;editGraphs=graphs;editVersion=Engine.Version;
        Text("SaveError").Text="";
        editMotion=motion;
        var client=Find<Grid>("Client");
        client.IsHitTestVisible=false;
        KeyboardNavigation.SetTabNavigation(client,KeyboardNavigationMode.None);
        var options=Find<Grid>("Options");
        options.Visibility=Visibility.Visible;
        options.IsHitTestVisible=true;
        if(Moving)options.BeginAnimation(UIElement.OpacityProperty,Tween(0,1,160));
        Enter(Find<Border>("Dialog"),18,230);
        SelectPane("General");DrawSettings();
        Btn("TabGeneral").Focus();
    }
    void SelectPane(string key){
        if(closingPrefs)return;
        var pane=Find<StackPanel>("Pane"+key);
        bool changed=pane.Visibility!=Visibility.Visible;
        foreach(var section in sections){
            Tag("Tab"+section,section==key);
            Find<StackPanel>("Pane"+section).Visibility=ShowIf(section==key);
        }
        Text("ModalTitle").Text=titles[Array.IndexOf(sections,key)];
        UpdateLookMotion();
        if(changed)Enter(pane,8,165);
    }
    void CloseSettings(){
        if(!editing||closingPrefs)return;
        if(!Moving){FinishClosing();return;}
        closingPrefs=true;
        var options=Find<Grid>("Options");
        options.IsHitTestVisible=false;
        var fade=Tween(options.Opacity,0,145);
        fade.Completed+=(s,e)=>FinishClosing();
        options.BeginAnimation(UIElement.OpacityProperty,fade);
        var transform=new TranslateTransform();
        Find<Border>("Dialog").RenderTransform=transform;
        transform.BeginAnimation(TranslateTransform.YProperty,Tween(0,10,145));
    }
    void FinishClosing(){
        closingPrefs=false;editing=false;
        if(invalidHex||!look.Equals(savedLook)){look=savedLook;ApplyLook(true);}
        Find<Grid>("Options").Visibility=Visibility.Collapsed;
        Find<Grid>("Options").BeginAnimation(UIElement.OpacityProperty,null);
        var client=Find<Grid>("Client");
        client.IsHitTestVisible=true;
        KeyboardNavigation.SetTabNavigation(client,KeyboardNavigationMode.Continue);
        Animate();
        if(!previewMode&&previousFocus!=null)Keyboard.Focus(previousFocus);
        previousFocus=null;
    }
    void LoadOptions(){
        if(!File.Exists(prefFile))return;
        var data=File.ReadAllText(prefFile).Split(' ');
        useTray=!data.Contains("quit");speed=!data.Contains("total");graphs=!data.Contains("no-graphs");
        motion=!data.Contains("no-motion");
        savedLook=look=Look.Read(data);ApplyLook(true);
        if(data.Contains("2.0.0"))Engine.Version="2.0.0";
        else if(data.Contains("1.10.4"))Engine.Version="1.10.4";
    }
    void CommitSettings(){
        if(!editing||closingPrefs)return;
        if(invalidHex){SelectPane("Look");Hex.Focus();Text("SaveError").Text="Нужно 6 символов HEX, например #32CBAC.";return;}
        if(editVersion!=Engine.Version&&(z||(!previewMode&&Engine.Running(Engine.Winws)))){
            SelectPane("Zap");
            Text("SaveError").Text="Перед сменой версии выключи Zapret.";
            return;
        }
        bool dirty=useTray!=editTray||speed!=editSpeed||graphs!=editGraphs||editVersion!=Engine.Version||editMotion!=motion||!look.Equals(savedLook);
        if(!dirty){CloseSettings();return;}
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(prefFile));
            string data=String.Join(" ",editTray?"tray":"quit",editSpeed?"speed":"total",editGraphs?"graphs":"no-graphs",editVersion,editMotion?"motion":"no-motion",look.Token);
            string staging=prefFile+".new";
            File.WriteAllText(staging,data);
            if(File.Exists(prefFile))File.Replace(staging,prefFile,null);
            else File.Move(staging,prefFile);
        }catch{Text("SaveError").Text="Не удалось записать настройки. Проверь доступ к папке.";return;}
        savedLook=look;
        useTray=editTray;speed=editSpeed;graphs=editGraphs;motion=editMotion;Engine.Version=editVersion;
        CloseSettings();Render();
    }
    void DrawSettings(){
        if(!editing)return;
        Tag("TrayOpt",editTray);Tag("SpeedOpt",editSpeed);
        Tag("MotionOpt",editMotion);
        Tag("PointerOpt",!look.Passive);
        Btn("PointerOpt").IsEnabled=editMotion&&look.Shape!=3;
        Text("TrayInfo").Text=editTray?"Крестик в главном окне скрывает Veyra VPN в области уведомлений. VPN продолжает работать.":"Крестик закрывает приложение. Если VPN подключён, Veyra VPN попросит подтвердить отключение.";
        Text("SpeedInfo").Text=editSpeed?"На главном экране видна текущая скорость загрузки и отдачи через VPN.":"На главном экране виден объём данных, полученных и отправленных за сеанс VPN.";
        Text("PreviewDown").Text=!available||(v&&!up)?"—":SizeText(editSpeed?rateDown:totalDown,editSpeed);
        Text("PreviewUp").Text=!available||(v&&!up)?"—":SizeText(editSpeed?rateUp:totalUp,editSpeed);
        Btn("GraphOpt").IsEnabled=editSpeed;
        var check=Find<Border>("CheckBox");
        check.Background=Brushes.Transparent;check.BorderBrush=Paint(editGraphs?"Ink":"Edge");

        Find<System.Windows.Shapes.Path>("Tick").Visibility=ShowIf(editGraphs);
        Text("ModalStatus").Text=statusLabel;
        Text("ModalServer").Text=profiles.Items.Count>0?profiles.Items[sub.Index].Name:"Не выбран";
        Text("ModalProtocol").Text=profiles.Items.Count>0?profiles.Items[sub.Index].TypeName:"—";
        Text("ModalCount").Text=profiles.Items.Count.ToString();
        Text("ConnectHint").Text=v?"Чтобы сменить сервер, отключи VPN и открой раздел «Серверы».":external?"Обнаружен другой VPN. Отключи его перед подключением через Veyra.":"Выбери сервер в разделе «Серверы» и нажми «Подключить» на главной странице.";
        Text("ZapState").Text=z?"Включён":"Выключен";
        Text("ZapFile").Text="general.bat";
        Text("ZState").Text=z?"Чтобы сменить версию, сначала выключи Zapret на нижней панели.":"При следующем включении Veyra VPN запустит general.bat из папки zapret-discord-youtube-"+editVersion+" на рабочем столе.";
        foreach(var name in new[]{"ZNew","ZOld"}){
            var b=Btn(name);bool selected=editVersion==(string)b.Content;
            b.Background=Brushes.Transparent;b.Foreground=Paint(selected?"Accent":"Ink");
            b.BorderBrush=Paint(selected?"Accent":"Edge");
        }
        Text("TgFile").Text="TgWsProxy_windows.exe";
        Text("AppVersion").Text="2.9";
        Text("CoreVersion").Text="Xray 26.11.9";
        Text("Adapter").Text="PulseTun";
    }
    public void Show(){W.Show();W.WindowState=WindowState.Normal;W.Activate();}
    void Feedback(string msg,bool error){
        feedbackError=error;Text("Feedback").Text=msg;Text("Feedback").Foreground=Paint(error?"Warning":"Muted");
    }
    void Tell(string msg){notice=msg;until=DateTime.Now.AddSeconds(8);DrawNotice();}
    void DrawNotice(){
        bool active=DateTime.Now<until;
        Find<Border>("Toast").Visibility=ShowIf(active&&page!="Home");
        Text("Message").Text=notice;
        Text("Info").Text=active?notice:
          v&&!up?"Адаптер недоступен. Переподключи VPN.":
          v?"Нажми кнопку, чтобы отключиться":
          profiles.Items.Count==0?"Добавь подписку, чтобы выбрать сервер":
          external?"Перед подключением отключи другой VPN":"Нажми кнопку, чтобы подключиться";
    }
    void EnableActions(){
        bool free=!busy&&!loading;
        foreach(string id in new[]{"Vpn","ZButton","TButton","Locations","Edit","Home","Prefs","Server","Exit"})Btn(id).IsEnabled=free;
        Btn("ZOld").IsEnabled=Btn("ZNew").IsEnabled=free&&!z;
        Btn("Apply").IsEnabled=free&&!v&&List.SelectedIndex>=0;
        Btn("Paste").IsEnabled=Btn("Fetch").IsEnabled=Url.IsEnabled=free&&!v;
        Btn("RefreshSub").IsEnabled=free&&!v&&!checking&&sub.Link!=""&&Url.Password.Length==0&&shown==profiles;
        Btn("RefreshSub").Content=loading?"Загрузка…":"Обновить подписку";
        Btn("CheckAll").IsEnabled=free&&!checking&&shown!=null&&shown.Items.Count>0;
        Btn("CheckAll").Content=checking?"Проверка…":"Проверить пинг";
        List.IsEnabled=Search.IsEnabled=!loading;
    }
    void Navigate(string target){
        if(busy||loading)return;
        if(target=="Prefs"){OpenSettings();return;}
        bool changed=page!=target;
        bool entering=page!="Locations"&&target=="Locations";
        page=target;Animate();
        Find<Grid>("Main").Visibility=ShowIf(target=="Home");
        Find<Grid>("Settings").Visibility=ShowIf(target=="Locations");
        if(changed)Enter(Find<Grid>(target=="Home"?"Main":"Settings"),12,210);
        Text("PageTitle").Text=target=="Home"?"Подключение":target=="Locations"?"Серверы":"Настройки";
        foreach(string id in new[]{"Home","Locations","Prefs"})Tag(id,target==id);
        if(target=="Locations")Find<Border>("SubscriptionEditor").Visibility=ShowIf(profiles.Items.Count==0||Url.Password.Length>0);
        if(entering){
            draft=new Subscription{Link=sub.Link,Body=sub.Body,Index=sub.Index};
            Url.Password="";Text("Placeholder").Text=sub.Link==""?"Ссылка на подписку https://…":"Ссылка сохранена. Можно вставить другую";
            Btn("Fetch").Content=sub.Link==""?"Загрузить серверы":"Обновить серверы";
            Fill(profiles,profiles.Items.Count==0?-1:sub.Index);
            if(profiles.Items.Count==0)Url.Focus();else Search.Focus();
        }else if(target!="Locations"){StopChecks();Url.Password="";draft=null;}
        DrawNotice();EnableActions();
    }
    void Filter(Profile preferred,bool showFastest=false){
        if(shown==null)return;
        string query=Search.Text.Trim();
        Text("SearchHint").Visibility=ShowIf(Search.Text=="");
        Btn("Clear").Visibility=ShowIf(Search.Text!="");
        var filtered=shown.Items.Where(x=>x.Name.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0||x.Details.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).OrderBy(x=>x.Milliseconds??long.MaxValue).ToList();
        if(List.ItemsSource==null||!List.Items.Cast<Profile>().SequenceEqual(filtered))List.ItemsSource=filtered;
        List.SelectedIndex=filtered.Count==0?-1:Math.Max(0,filtered.IndexOf(preferred));
        if(List.SelectedIndex>=0){
            if(showFastest){
                List.ScrollIntoView(filtered[0]);
                var scroll=VisualTreeHelper.GetChildrenCount(List)>0?VisualTreeHelper.GetChild(List,0) as ScrollViewer:null;
                if(scroll!=null)scroll.ScrollToTop();
            }else List.ScrollIntoView(List.SelectedItem);
        }
        Find<StackPanel>("Empty").Visibility=ShowIf(filtered.Count==0);
        List.Visibility=ShowIf(filtered.Count!=0);
        bool has=shown.Items.Count>0;
        Text("EmptyTitle").Text=has?"Ничего не найдено":"Список серверов пуст";
        Text("EmptyHelp").Text=has?"Измени запрос или очисти поиск.":"Вставь ссылку от своего VPN-провайдера и загрузи серверы.";
        ShowCount();
        EnableActions();
    }
    void Fill(Profiles items,int index){
        StopChecks();shown=items;
        Search.Text="";
        Filter(index>=0?items.Items[index]:null,true);
        Feedback(v?"Чтобы изменить подписку или сервер, сначала отключи VPN.":
          items.Items.Count==0?"Ссылка хранится в зашифрованном виде в твоём профиле Windows.":
          "Выбери сервер и подтверди выбор."+(items.Skipped>0?" Пропущено записей — "+items.Skipped:""),false);
    }
    static int MatchProfile(Profiles items,Profile old){
        if(old==null)return -1;
        int exact=items.Items.FindIndex(x=>x.Name==old.Name&&x.Endpoint==old.Endpoint&&x.Details==old.Details);
        if(exact>=0)return exact;
        var names=items.Items.Where(x=>x.Name==old.Name).ToList();
        return names.Count==1?items.Items.IndexOf(names[0]):-1;
    }
#if TEST
    string testResponse;
    async Task CheckRefresh(){
        string file=Subscription.FileName;
        try{
            Subscription.FileName=Path.Combine(Engine.Root,"Fixtures","refresh-test.dat");
            string one="trojan://demo@example.org:443#First",two="trojan://demo@example.net:443#Second";
            profiles=Profiles.Parse(one+"\n"+two);
            sub=new Subscription{Link="https://example.org/demo",Body=one+"\n"+two,Index=1};
            Render();ClickTest("Locations");testResponse=two+"\n"+one;
            if(!Btn("RefreshSub").IsEnabled)throw new Exception("No refresh button");
            ClickTest("RefreshSub");while(loading)await Task.Delay(20);
            var saved=Subscription.Load();
            if(saved.Index!=0||saved.Body!=testResponse||checking)throw new Exception("Refresh did not preserve chosen profile");
            testResponse="invalid";
            await Fetch(true);
            if(profiles.Items.Count!=2||Subscription.Load().Body!=saved.Body)throw new Exception("Invalid refresh");
            testResponse=one;
            await Fetch(true);
            if(shown.Items.Count!=1||Subscription.Load().Body!=saved.Body)throw new Exception("Unexpected server replacement");
            Console.WriteLine("OK refresh, preserve selected profile, invalid and missing server");
        }finally{Subscription.FileName=file;testResponse=null;ClickTest("Home");}
    }
#endif
    async Task Fetch(bool refresh=false){
        if(loading||v||busy)return;
        string link=refresh?sub.Link:Url.Password.Trim();
        if(link=="")link=draft.Link;
        if(link==""){Feedback("Сначала вставь ссылку на подписку.",true);return;}
        StopChecks();loading=true;Feedback("Загружаю список серверов…",false);
        EnableActions();
        try{
#if TEST
            string body=previewMode?testResponse:await Task.Run(()=>Subscription.Fetch(link));
#else
            string body=await Task.Run(()=>Subscription.Fetch(link));
#endif
            Profiles parsed=await Task.Run(()=>Profiles.Parse(body));
            if(parsed.Items.Count==0)throw new Problem("Нет подходящих серверов. Нужен список ключей, Base64 или JSON для Xray.");
            int preferred=MatchProfile(parsed,List.SelectedItem as Profile);
            int saved=refresh&&profiles.Items.Count>0?MatchProfile(parsed,profiles.Items[sub.Index]):-1;
            var next=new Subscription{Link=link,Body=body,Index=Math.Max(0,saved)};
            if(saved>=0){
                try{next.Save();}catch{Feedback("Не удалось сохранить обновление. Прежняя подписка сохранена.",true);return;}
                profiles=parsed;sub=next;Render();
            }
            draft=next;
            Fill(parsed,preferred>=0?preferred:next.Index);
            if(refresh)Feedback(saved>=0?"Подписка обновлена.":"Выбери новый сервер, чтобы сохранить обновление.",false);
            Url.Password="";Find<Border>("SubscriptionEditor").Visibility=Visibility.Collapsed;Text("Placeholder").Text="Ссылка загружена. Выбери сервер";
        }catch(Problem ex){Feedback(ex.Message,true);}
        catch(System.Net.WebException ex){
            var res=ex.Response as System.Net.HttpWebResponse;
            Feedback(res==null?"Сервис недоступен. Проверь интернет и ссылку.":"Сервис вернул ошибку "+(int)res.StatusCode+". Проверь подписку.",true);
            if(res!=null)res.Dispose();
        }catch{Feedback("Не удалось разобрать подписку. Проверь её формат.",true);}
        finally{
            loading=false;EnableActions();
        }
    }
    void Apply(){
        if(loading||busy||v||List.SelectedIndex<0)return;
        if(Url.Password.Trim()!=""){Feedback("Сначала загрузи серверы по новой ссылке.",true);return;}
        draft.Index=shown.Items.IndexOf((Profile)List.SelectedItem);
        try{draft.Save();}catch{Feedback("Не удалось сохранить подписку в профиле Windows.",true);return;}
        sub=draft;profiles=shown;Render();Navigate("Home");
    }
    async Task Run(string id,Action action){
        if(busy||loading)return;
        bool wasConnected=up;
        busy=true;EnableActions();
        var orbit=Find<System.Windows.Shapes.Ellipse>("Orbit");
        if(id=="Vpn"){
            if(Moving&&page=="Home"&&look.Shape!=3)cloud.Connecting(true);
            Status(v?"Отключение…":"Подключение…");
            Find<System.Windows.Shapes.Path>("PowerIcon").Visibility=Visibility.Hidden;
            orbit.Visibility=Visibility.Visible;
            orbit.RenderTransform=new RotateTransform();
            orbit.RenderTransform.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(0,360,TimeSpan.FromSeconds(1.3)){RepeatBehavior=RepeatBehavior.Forever});
        }
        Tell(id=="TButton"?"Переключаю TGWSProxy…":id=="Vpn"&&v?"Завершаю сеанс…":"Подтверди запрос Windows, если он появится.");
        try{await Task.Run(action);until=DateTime.MinValue;if(id=="Vpn"&&!Engine.Alive)hadVpn=false;}
        catch(Problem ex){Tell(ex.Message);}
        catch(System.ComponentModel.Win32Exception ex){Tell(ex.NativeErrorCode==1223?"Запрос прав отменён.":"Ошибка Windows "+ex.NativeErrorCode+". Проверь права запуска.");}
        catch{Tell("Не удалось выполнить команду. Проверь файлы программы.");}
        finally{
            orbit.RenderTransform=new RotateTransform();orbit.Visibility=Visibility.Hidden;
            Find<System.Windows.Shapes.Path>("PowerIcon").Visibility=Visibility.Visible;
            busy=false;Refresh();
            if(id=="Vpn"){
                cloud.Connecting(false);
                if(wasConnected!=up&&Moving&&page=="Home"&&look.Shape!=3)
                    cloud.Ripple(333,161,up?1:-1);
            }
        }
    }
    sealed class NetworkState {
        public bool Alive,Up,External,Zap,Tg,TgReady,TgExists,Stats;
        public int Port;
        public long Received,Sent;
    }
    int revision;
    bool polling;
    NetworkState latest=new NetworkState{Port=1443,TgExists=true,TgReady=true};
    static NetworkState ReadNetwork(bool alive,string winws){
        var network=NetworkInterface.GetAllNetworkInterfaces();
        var tun=network.FirstOrDefault(n=>n.Name.Equals("PulseTun",StringComparison.OrdinalIgnoreCase)&&n.OperationalStatus==OperationalStatus.Up);
        var state=new NetworkState{
            Alive=alive,Up=alive&&tun!=null,
            External=Engine.ExternalVpn(network),
            Zap=Engine.Running(winws),Tg=Engine.Running(Engine.Tg),
            Port=Engine.TgPort(),TgExists=File.Exists(Engine.Tg)
        };
        state.TgReady=state.Tg&&Engine.TgReady(state.Port);
        if(state.Up){
            try{
                var data=tun.GetIPStatistics();
                state.Received=data.BytesReceived;state.Sent=data.BytesSent;state.Stats=true;
            }catch{state.Stats=false;}
        }
        return state;
    }
    void ApplyNetwork(NetworkState state){
        latest=state;
        v=state.Alive;up=state.Up;external=state.External;z=state.Zap;t=state.Tg;
        if(v&&!hadVpn){clock.Restart();ResetStats();}
        if(!v&&hadVpn)Tell("VPN отключился. Проверь подключение.");
        if(!v&&clock.IsRunning){clock.Reset();ResetStats();}
        hadVpn=v;
        if(up){
            if(state.Stats)Sample(state.Received,state.Sent,clock.Elapsed.TotalSeconds);
            else available=false;
        }
        Render();
    }
    void NetworkError(){Tell("Не удалось проверить состояние сети в Windows.");EnableActions();}
    // Only the UI thread owns Engine's mutable VPN process and the user's version choice.
    async Task PollAsync(){
        if(busy||polling)return;
        polling=true;
        int started=revision;
        try{
            string winws=Engine.Winws;
            bool alive=Engine.Alive;
            var state=await Task.Run(()=>ReadNetwork(alive,winws));
            if(!busy&&timer.IsEnabled&&started==revision&&winws==Engine.Winws&&alive==Engine.Alive)
                ApplyNetwork(state);
        }catch{if(!busy&&timer.IsEnabled&&started==revision)NetworkError();}
        finally{polling=false;}
    }
    void Refresh(){
        revision++;
        try{ApplyNetwork(ReadNetwork(Engine.Alive,Engine.Winws));}
        catch{NetworkError();}
    }
    void Render(){
        int port=latest.Port;
        Tag("Vpn",up);Tag("ZButton",z);Tag("TButton",t);
        Btn("Hide").ToolTip=useTray?"Скрыть в трей":"Закрыть приложение";
        Find<Border>("External").Visibility=ShowIf(external);
        Status(up?"VPN подключён":v?"Нет соединения":"VPN выключен");

        Text("TState").Text=t?(latest.TgReady?"Прокси включён":"Порт пока недоступен"):latest.TgExists?"Прокси для Telegram выключен":"Файл программы не найден";
        Text("Port").Text=port>0?port.ToString():"Неизвестен";
        Btn("ZButton").ToolTip="Zapret "+Engine.Version+"  ·  "+(z?"Включён":"Выключен");
        Btn("TButton").ToolTip=Text("TState").Text;
        int count=profiles.Items.Count;bool has=count>0;
        Text("SubState").Text=Track(has?"Серверов — "+count:"Нет подписки");
        Text("ActionLabel").Text=Track(v?"Отключить":has?"Подключить":"Добавить подписку");
        Text("NavCount").Text=has?"["+count+"]":"";
        Text("ServerLabel").Text=Track(has?"Выбранный сервер":"Сервер VPN");
        Find<Image>("ServerFlag").Source=has?profiles.Items[sub.Index].Flag:Flags.For("");
        Text("ServerName").Text=has?profiles.Items[sub.Index].DisplayName:"Выбрать сервер";
        Text("Protocol").Text=has?profiles.Items[sub.Index].TypeName:"";
        Find<Border>("ProtocolBox").Visibility=ShowIf(has);
        Btn("Vpn").ToolTip=v?"Отключить VPN":has?"Подключить VPN":"Добавить подписку";
        if(tray!=null&&tray.Text!="Veyra VPN  ·  "+statusLabel)tray.Text="Veyra VPN  ·  "+statusLabel;
        DisplayStats();DrawNotice();EnableActions();DrawSettings();
    }
    long totalDown,totalUp;
    double rateDown,rateUp,last=-1;
    bool available=true;
    readonly Queue<double> down=new Queue<double>(),send=new Queue<double>();
    void ResetStats(){
        totalDown=totalUp=0;rateDown=rateUp=0;last=-1;available=true;
        down.Clear();send.Clear();
    }
    static void Push(Queue<double> q,double value){q.Enqueue(value);while(q.Count>18)q.Dequeue();}
    void Sample(long rec,long sent,double seconds){
        double dt=seconds-last;
        rateDown=last<0||dt<=0?0:Math.Max(0,rec-totalDown)/dt;
        rateUp=last<0||dt<=0?0:Math.Max(0,sent-totalUp)/dt;
        totalDown=rec;totalUp=sent;last=seconds;available=true;
        Push(down,rateDown);Push(send,rateUp);
    }
    static string SizeText(double bytes,bool perSecond){
        string[] units={"Б","КБ","МБ","ГБ","ТБ"};int n=0;
        while(bytes>=1024&&n<units.Length-1){bytes/=1024;n++;}
        return bytes.ToString(n==0||bytes>=10?"0":"0.#")+" "+units[n]+(perSecond?"/с":"");
    }
    void Chart(string id,Queue<double> values){
        var line=Find<System.Windows.Shapes.Polyline>(id+"Line");
        line.Visibility=ShowIf(speed&&graphs&&available&&(!v||up));
        var points=new PointCollection();
        double max=values.Count>0?Math.Max(1,values.Max()):1;
        int offset=18-values.Count;
        for(int i=0;i<18;i++)points.Add(new Point(1+i*3,18-(i<offset?0:16*values.ElementAt(i-offset)/max)));
        line.Points=points;
    }
    void DisplayStats(){
        var span=clock.Elapsed;
        Text("Time").Text=((int)span.TotalHours).ToString("00")+span.ToString(@"\:mm\:ss");
        Text("Download").Text=!available||(v&&!up)?"—":SizeText(speed?rateDown:totalDown,speed);
        Text("Upload").Text=!available||(v&&!up)?"—":SizeText(speed?rateUp:totalUp,speed);
        Text("Download").ToolTip="Получено за сеанс — "+SizeText(totalDown,false);
        Text("Upload").ToolTip="Отправлено за сеанс — "+SizeText(totalUp,false);
        Chart("Download",down);Chart("Upload",send);
    }
#if TEST
    int[] Snapshot(FrameworkElement element,string name){
        W.UpdateLayout();
        int width=(int)element.ActualWidth,height=(int)element.ActualHeight;
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(element);
        var pixels=new int[width*height];bitmap.CopyPixels(pixels,width*4,0);
        if(name!=null){
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bitmap));
            using(var f=File.Create(Path.Combine(Engine.Root,"Fixtures",name+".png")))enc.Save(f);
        }
        return pixels;
    }
    void ClickTest(string id){Btn(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    async Task CheckMoving(string stage){
        var image=Find<Image>("Cloud");
        var a=Snapshot(image,null);
        await Task.Delay(480);
        var b=Snapshot(image,null);
        int count=a.Where((p,i)=>p!=b[i]).Count();
        Console.WriteLine("Live "+stage+" changed pixels = "+count);
        if(count<6000)throw new Exception("Cloud stopped");
    }
    Button FindAction(DependencyObject parent,string action){
        if(parent==null)return null;
        var button=parent as Button;
        if(button!=null&&button.Tag as string==action)return button;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
            var hit=FindAction(VisualTreeHelper.GetChild(parent,i),action);
            if(hit!=null)return hit;
        }
        return null;
    }
    public async Task CheckWindow(){
        Directory.CreateDirectory(Path.Combine(Engine.Root,"Fixtures"));
        Console.WriteLine("Windows animation="+SystemParameters.ClientAreaAnimation+", focus="+W.IsActive);
        await Task.Delay(420);
        await CheckMoving("startup");
        foreach(string key in new[]{"ZButton","TButton"}){
            var toggle=Btn(key);
            if(!toggle.IsVisible||toggle.TranslatePoint(new Point(),W).X<Btn("Vpn").TranslatePoint(new Point(),W).X+Btn("Vpn").ActualWidth)
                throw new Exception("Toggle placement");
            Tag(key,true);await Task.Delay(220);
            var dot=(FrameworkElement)toggle.Template.FindName("dot",toggle);
            if(dot.HorizontalAlignment!=HorizontalAlignment.Right)throw new Exception("Toggle on");
            Tag(key,false);await Task.Delay(220);
            if(dot.HorizontalAlignment!=HorizontalAlignment.Left)throw new Exception("Toggle off");
        }
        Console.WriteLine("OK service switch placement and both visual states");
        await cloud.CheckTimers();
        var surface=Find<Image>("Cloud");
        var spot=cloud.VisiblePoint();
        Point onCloud=surface.TranslatePoint(spot,W);
        if(W.InputHitTest(onCloud)!=surface||!CanPoint)throw new Exception("Cloud outside mouse hit area");
        surface.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){RoutedEvent=UIElement.MouseLeftButtonDownEvent});
        // The live test window is offscreen. A routed event uses the real, distant pointer.
        if(cloud.Clicked)throw new Exception("Distant click wave");
        if(!cloud.PressAt(spot.X,spot.Y)||!cloud.Clicked)throw new Exception("No click wave");
        ReleaseParticles();
        Console.WriteLine("OK WPF hit-test and routed click");
        cloud.Play(true,true);
        W.Hide();await Task.Delay(240);
        if(!cloud.Paused)throw new Exception("Hidden timer still running");
        var still=Snapshot(Find<Image>("Cloud"),null);
        await Task.Delay(280);
        if(!still.SequenceEqual(Snapshot(Find<Image>("Cloud"),null)))throw new Exception("Hidden cloud running");
        W.Show();await Task.Delay(300);await CheckMoving("restore");
        profiles=new Profiles();
        for(int i=1;i<=62;i++)profiles.Items.Add(new Profile{Name="Сервер "+i,Protocol="vless"});
        Render();ClickTest("Locations");await Task.Delay(370);
        if(!cloud.Paused)throw new Exception("Timer still running on servers");
        var row=(ListBoxItem)List.ItemContainerGenerator.ContainerFromIndex(0);
        var more=FindAction(row,"details");
        var ping=FindAction(row,"delay");
        if(more==null||ping==null)throw new Exception("Missing row actions");
        mockPing=host=>Task.FromResult((long?)87);
        ping.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for(int i=0;i<30&&profiles.Items[0].Delay=="…";i++)await Task.Delay(100);
        if(!(profiles.Items[0].Delay??"").EndsWith(" мс"))throw new Exception("Loopback ping");
        mockPing=null;
        Console.WriteLine("OK manual route check (mock)");
        more.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var details=(System.Windows.Controls.Primitives.Popup)more.Template.FindName("details",more);
        if(!details.IsOpen||details.DataContext!=profiles.Items[0])throw new Exception("Server details");
        details.IsOpen=false;
        ClickTest("Edit");
        if(Find<Border>("SubscriptionEditor").Visibility!=Visibility.Visible)throw new Exception("Subscription editor");
        ClickTest("Locations");await Task.Delay(170);
        Console.WriteLine("OK server details and subscription editor");
        List.SelectedIndex=15;List.ScrollIntoView(List.SelectedItem);await Task.Delay(200);
        var before=Snapshot(List,null);
        ClickTest("Prefs");
        if(!Find<Grid>("Options").HasAnimatedProperties)throw new Exception("No dialog animation");
        await Task.Delay(440);
        var under=Snapshot(List,null);
        Snapshot((FrameworkElement)W.Content,"servers-settings");
        if(under.Count(p=>(p&255)>195)>under.Length/5)throw new Exception("Light background");
        if(!List.IsEnabled||Find<Grid>("Client").IsHitTestVisible)throw new Exception("Modal state");
        ClickTest("TabZap");await Task.Delay(210);ClickTest("TabGeneral");await Task.Delay(230);
        ClickTest("TabLook");await Task.Delay(240);
        ClickTest("Theme1");ClickTest("Shape1");await Task.Delay(270);
        var light=Snapshot(List,null);
        if(light.Count(p=>(p&255)>195)<light.Length/2)throw new Exception("Light palette did not reach server list");
        ClickTest("TabGeneral");await Task.Delay(190);
        ClickTest("MotionOpt");
        if(editMotion||!motion)throw new Exception("Staged motion setting");
        var knob=(FrameworkElement)Btn("MotionOpt").Template.FindName("dot",Btn("MotionOpt"));
        if(!knob.RenderTransform.HasAnimatedProperties)throw new Exception("No switch motion");
        await Task.Delay(220);ClickTest("CancelPrefs");await Task.Delay(400);
        var after=Snapshot(List,null);
        if(editing||!motion||page!="Locations"||List.SelectedIndex!=15||!Find<Grid>("Client").IsHitTestVisible)throw new Exception("Return from dialog");
        if(!before.SequenceEqual(after))throw new Exception("Server list changed");
        Console.WriteLine("OK dark list before, under and after settings, 62 servers, selection preserved");
        ClickTest("Home");await Task.Delay(350);await CheckMoving("after navigation");
        Console.WriteLine("OK modal, tab and switch transitions");
        await TestPingOrder();
        await CheckRefresh();
    }
    public void TestUI(Profiles data){
        var sim=new Cloud(new Image());
        sim.TestReactions();
        CheckNetworkDisplay();
        cloud.TestFrames();
        if(statusLabel!="VPN выключен"||Text("VState").Inlines.Count!=2)throw new Exception("Status caption");
        Preview("home.png");Navigate("Locations");Preview("subscription.png");
        Navigate("Home");Navigate("Prefs");Preview("settings.png");
        foreach(string section in sections){
            SelectPane(section);if(section!="General")Preview("settings-"+section+".png");
        }
        SelectPane("General");
        Btn("SpeedOpt").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Render();
        if(editSpeed||!speed||Btn("GraphOpt").IsEnabled)throw new Exception("Staged values");
        Btn("CancelPrefs").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(editing||!speed||page!="Home")throw new Exception("Cancel settings");
        Navigate("Locations");Search.Text="query";OpenSettings();CloseSettings();
        if(page!="Locations"||Search.Text!="query")throw new Exception("Page restore");
        Navigate("Home");
        prefFile=Path.Combine(Engine.Root,"Fixtures","settings-test.txt");
        OpenSettings();ClickTest("PointerOpt");editTray=false;editGraphs=false;editMotion=false;editVersion="1.10.4";CommitSettings();
        if(editing||useTray||graphs||Engine.Version!="1.10.4")throw new Exception("Save settings");
        useTray=true;graphs=true;motion=true;Engine.Version="2.0.0";LoadOptions();
        if(useTray||graphs||motion||!look.Passive||Engine.Version!="1.10.4")throw new Exception("Load settings");
        OpenSettings();editTray=true;editGraphs=true;editMotion=true;look.Passive=false;editVersion="2.0.0";z=true;CommitSettings();
        if(!editing||useTray||Engine.Version!="1.10.4")throw new Exception("Zapret version lock");
        z=false;CommitSettings();
        if(editing||!useTray||!graphs||Engine.Version!="2.0.0")throw new Exception("Restore defaults");
        Console.WriteLine("OK settings: preview, cancel, save, reload, active Zapret lock");
        profiles=data;
        string[] places={"🇫🇮 Финляндия-1","Беларусь-1","Франция-1","Нидерланды-1","Германия-4","Польша-2"};
        for(int i=0;i<profiles.Items.Count;i++){
            profiles.Items[i].Name=places[i];
            profiles.Items[i].Indicate((80+i*5)+" мс",i<4?"#40C97A":"#EDB23B");
        }
        sub.Index=0;sub.Link="https://example.org";
        Render();OpenAppearance();
        ClickTest("Theme1");ClickTest("Shape1");ClickTest("Rate2");
        Preview("appearance-light.png");CommitSettings();
        Preview("home-light.png");Navigate("Locations");Preview("servers-light.png");Navigate("Home");
        var reopened=new Panel(true);reopened.prefFile=prefFile;reopened.LoadOptions();
        if(reopened.look.Token!="look=1.auto.1.2")throw new Exception("Reload appearance");
        OpenAppearance();ClickTest("Theme3");ClickTest("Shape2");ClickTest("Rate0");
        CommitSettings();Preview("home-amethyst.png");
        OpenAppearance();ClickTest("Theme2");ClickTest("Shape0");CommitSettings();Preview("home-ocean.png");Navigate("Locations");Preview("servers-ocean.png");Navigate("Home");
        OpenAppearance();ClickTest("Tint2");ClickTest("Shape3");
        if(look.Hex!="29D5AA"||Btn("Rate1").IsEnabled||Find<Image>("Cloud").Visibility!=Visibility.Collapsed)throw new Exception("No cloud");
        Hex.Text="#XYZ";CommitSettings();
        if(!invalidHex||!editing)throw new Exception("Invalid HEX accepted");
        Hex.Text="#43cafd";CommitSettings();
        if(editing||savedLook.Hex!="43CAFD")throw new Exception("HEX save");
        OpenAppearance();ClickTest("ResetLook");CloseSettings();
        if(look.Hex!="43CAFD"||look.Shape!=3)throw new Exception("Cancel reset");
        OpenAppearance();ClickTest("ResetLook");CommitSettings();
        if(!look.Equals(Look.Default)||!savedLook.Equals(Look.Default))throw new Exception("Appearance reset");
        if(!Look.Read(new[]{"look=10.X.0.1"}).Equals(Look.Default))throw new Exception("Appearance fallback");
        Console.WriteLine("OK 4 palettes, cloud modes, HEX validation, new instance reload, cancel, reset");
        Render();Navigate("Locations");Preview("locations.png");
        Search.Text="Польша";
        if(List.Items.Count!=1||data.Items.IndexOf((Profile)List.SelectedItem)!=5)throw new Exception("Filter selection");
        Search.Text="absent";if(Btn("Apply").IsEnabled)throw new Exception("Empty list");
        Navigate("Home");external=false;v=up=z=t=true;
        for(int i=0;i<18;i++)Sample(i*1700000+i%3*580000,i*380000+i%5*60000,i+1);
        if(rateDown!=2280000||rateUp!=440000)throw new Exception("traffic");
        Render();Text("Time").Text="00:00:18";Preview("connected-demo.png");
        Navigate("Locations");if(Btn("Apply").IsEnabled||Btn("Fetch").IsEnabled)throw new Exception("VPN profile lock");
    }
    void Preview(string file){
        var root=(FrameworkElement)W.Content;
        W.Content=null;
        root.Resources.MergedDictionaries.Add(W.Resources);
        root.SetValue(System.Windows.Documents.TextElement.ForegroundProperty,W.Foreground);
        root.SetValue(System.Windows.Documents.TextElement.FontSizeProperty,W.FontSize);
        root.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,W.FontFamily);
        root.Measure(new Size(W.Width,W.Height));root.Arrange(new Rect(0,0,W.Width,W.Height));root.UpdateLayout();
        var bitmap=new RenderTargetBitmap((int)W.Width,(int)W.Height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(root);root.Resources.MergedDictionaries.Clear();W.Content=root;var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using(var f=File.Create(file))encoder.Save(f);
    }

#endif
}
class Entry {
    [STAThread] public static int Main(string[] args){
        bool appearance=args.Length==1&&args[0]=="--appearance";
        bool settings=appearance||(args.Length==1&&args[0]=="--settings");
        if(args.Length>0&&!settings)return Engine.Worker(args);
        bool first;
        using(var instance=new Mutex(true,@"Local\PulsePanel-v1",out first))
        using(var restore=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\PulsePanel-show-v1")){
            if(!first){restore.Set();return 0;}
            try{
                var app=new Application();var ui=new Panel(false);
                if(settings)ui.W.Loaded+=(s,e)=>{if(appearance)ui.OpenAppearance();else ui.OpenSettings();};
                var listener=ThreadPool.RegisterWaitForSingleObject(restore,(o,t)=>app.Dispatcher.BeginInvoke((Action)ui.Show),null,-1,false);
                var result=app.Run(ui.W);listener.Unregister(null);return result;
            }catch(Exception e){MessageBox.Show("Не удалось открыть Veyra VPN. "+e.GetType().Name,"Veyra VPN");return 1;}
        }
    }
}
}



