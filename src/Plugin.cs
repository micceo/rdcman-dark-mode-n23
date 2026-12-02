using System;
using System.ComponentModel.Composition;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Xml;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using Microsoft.Win32;
using RdcMan;
using RDCMan.Nodes;
// Shows which build is installed: [Reflection.AssemblyName]::GetAssemblyName(path).Version
// or the informational version. The build script adds no Win32 version resource,
// so Explorer's file properties stay empty.
[assembly: System.Reflection.AssemblyVersion("0.2.5.0")]
[assembly: System.Reflection.AssemblyFileVersion("0.2.5.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("0.2.5-n23")]
namespace RdcManTheme {
 public enum ThemeMode { Light,Dark,System }
 // User-visible texts: English by default, German for a German UI culture.
 sealed class UiText {
  public string Menu,Light,Dark,System,SkipExitQuestion,Disable,RemoveTitle,RemoveMessage;
  internal static UiText For(System.Globalization.CultureInfo culture) {
   if(culture!=null && culture.TwoLetterISOLanguageName=="de") return new UiText{
    Menu="Darstellung",Light="Hell",Dark="Dunkel",System="Windows-Einstellung",SkipExitQuestion="Beim Beenden nicht nach aktiven Verbindungen fragen",Disable="Für Deinstallation deaktivieren",
    RemoveTitle="Theme entfernen",RemoveMessage="RDCMan jetzt schließen, danach Plugin.RDCManTheme.dll aus dem Programmordner entfernen. Die Plugin-Einstellung wird beim regulären Beenden nicht mehr gespeichert."};
   return new UiText{
    Menu="Appearance",Light="Light",Dark="Dark",System="Use Windows setting",SkipExitQuestion="Don't ask about active connections on exit",Disable="Disable for uninstall",
    RemoveTitle="Remove theme",RemoveMessage="Close RDCMan now, then remove Plugin.RDCManTheme.dll from the program folder. The plugin setting will no longer be saved when RDCMan exits normally."};
  }
 }
 [Export(typeof(IPlugin))]
 public sealed class ThemePlugin : IPlugin,IMessageFilter {
  IPluginContext context;
  ToolStripMenuItem menu,light,dark,system,skipExit;
  ThemeMode mode=ThemeMode.Dark;
  bool forget,started,stopped,observing;
  IntPtr dialogHook;
  HookProc dialogCallback;
  bool preparingDialog;
  // Set while Windows is ending the session (log off, restart, shut down).
  bool endingSession;
  // User setting: also answer the exit question when RDCMan is closed normally.
  bool skipExitQuestion;
  public bool SkipExitQuestion {get{return skipExitQuestion;}}
  // RDCMan's MainForm.AnyActive asks this on every exit while servers are
  // connected. During a Windows session end nobody may be there to answer.
  public const string ActiveConnectionsQuestion="There are active connections. Are you sure?";
  readonly HashSet<Form> confirmingDialogs=new HashSet<Form>();
  // WinForms truncates Opacity*255 to a byte; 0.005 yields alpha 1 (invisible but hit-testable).
  internal const double ConfirmationOpacity=0.005;
  [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
  readonly ConditionalWeakTable<Form,OpeningDialog> openingDialogs=new ConditionalWeakTable<Form,OpeningDialog>();
  sealed class OpeningDialog {public double Opacity;public bool Revealed;}
  [StructLayout(LayoutKind.Sequential)] struct CWPSTRUCT {public IntPtr LParam,WParam;public uint Message;public IntPtr Window;}
  [StructLayout(LayoutKind.Sequential)] struct WINDOWPOS {public IntPtr Window,After;public int X,Y,Width,Height;public uint Flags;}
  delegate IntPtr HookProc(int code,IntPtr wParam,IntPtr lParam);
  [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int id,HookProc callback,IntPtr module,uint thread);
  [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr wParam,IntPtr lParam);
  [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
  [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
  [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr window,IntPtr rectangle,IntPtr region,uint flags);
  [DllImport("user32.dll")] static extern bool EndDialog(IntPtr dialog,IntPtr result);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,System.Text.StringBuilder name,int size);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window,System.Text.StringBuilder text,int size);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint GetDlgItemText(IntPtr dialog,int item,System.Text.StringBuilder text,int size);
  internal static Func<bool> WindowsThemeReader=WindowsDark;
  public ThemeMode Mode {get{return mode;}}
  // Optional startup-patched EXE calls this before exposing MainForm.
  // Capture the original palette before applying the saved mode; normal MEF
  // PreLoad/PostLoad still own the plugin instance and its complete lifecycle.
  public static void PrepareFirstFrame(Control form,XmlNode settings) {
   var stored=ThemeMode.Dark;
   var node=settings==null?null:settings.SelectSingleNode("//plugin[@path='Plugin.RDCManTheme']/theme");
   ThemeMode parsed;
   if(node!=null && node.Attributes["mode"]!=null && Enum.TryParse(node.Attributes["mode"].Value,out parsed) && Enum.IsDefined(typeof(ThemeMode),parsed))stored=parsed;
   Theme.SetDark(stored==ThemeMode.Dark || (stored==ThemeMode.System && WindowsThemeReader()));
   Theme.Apply(form);
  }
  public void PreLoad(IPluginContext pluginContext,XmlNode settings) {
   context=pluginContext;
   var node=settings==null?null:settings.SelectSingleNode("theme");
   ThemeMode stored;
   if(node!=null && node.Attributes["mode"]!=null && Enum.TryParse(node.Attributes["mode"].Value,out stored) && Enum.IsDefined(typeof(ThemeMode),stored))mode=stored;
   bool skip;skipExitQuestion=node!=null && node.Attributes["skipExitQuestion"]!=null && bool.TryParse(node.Attributes["skipExitQuestion"].Value,out skip) && skip;
   // PreLoad runs before RDCMan opens its saved server files. Apply the saved
   // mode here so file loading and newly added controls already use the theme.
   BeginObserving();SetMode(mode);
  }
  public void PostLoad(IPluginContext pluginContext) {
   if(started)return;started=true;context=pluginContext;
   var text=UiText.For(System.Globalization.CultureInfo.CurrentUICulture);
   menu=new ToolStripMenuItem(text.Menu);
   light=new ToolStripMenuItem(text.Light,null,(s,e)=>SetMode(ThemeMode.Light));
   dark=new ToolStripMenuItem(text.Dark,null,(s,e)=>SetMode(ThemeMode.Dark));
   system=new ToolStripMenuItem(text.System,null,(s,e)=>SetMode(ThemeMode.System));
   skipExit=new ToolStripMenuItem(text.SkipExitQuestion,null,(s,e)=>SetSkipExitQuestion(!skipExitQuestion)){Checked=skipExitQuestion};
   menu.DropDownItems.AddRange(new ToolStripItem[]{light,dark,system,new ToolStripSeparator(),skipExit,new ToolStripSeparator(),new ToolStripMenuItem(text.Disable,null,DisableForRemoval)});
   context.MainForm.MainMenuStrip.Items.Add(menu);
   BeginObserving();
   ObserveForms();SetMode(mode);
   var tree=context.Tree as TreeView;
   if(tree!=null)tree.AfterSelect+=TreeSelectionChanged;
   try{WatchConnections(true);}catch(Exception ex){System.Diagnostics.Trace.WriteLine("RDCMan theme: connection state events unavailable: "+ex.Message);}
   QueueServerImages();
  }
  // RDCMan gives every server node ImageIndex=ConnectedServer (blue) and
  // SelectedImageIndex=ConnectedSelectedServer (green), and TreeView shows the
  // selected image only on the selected node. Other nodes of the same server
  // (smart groups, Connected, Reconnect, Favorites) stayed blue. Show the
  // selected image on every node of the selected server. RDCMan resets the
  // indexes on each connection state change, ServerRef copies them from its
  // Server, and the status sort maps them back with TranslateImage(...,false).
  internal static Func<TreeNode,object> ServerOf=node=>{var server=node as ServerBase;return server==null?null:server.ServerNode;};
  internal static Func<int,bool,int> ServerImage=TranslateServerImage;
  static int[][] serverImages; // [0]=plain, [1]=selected, indexed by ImageConstants
  static int TranslateServerImage(int image,bool selected) {
   if(serverImages==null) {
    serverImages=new int[2][]{new int[0],new int[0]};
    try {
     // ServerTree is internal; its public static TranslateImage holds the mapping.
     var translate=typeof(IPlugin).Assembly.GetType("RdcMan.ServerTree")?.GetMethod("TranslateImage",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);
     var constants=typeof(IPlugin).Assembly.GetType("RdcMan.ImageConstants");
     if(translate!=null && constants!=null && constants.IsEnum) {
      int count=0;foreach(var value in Enum.GetValues(constants))count=Math.Max(count,Convert.ToInt32(value)+1);
      var table=new int[2][]{new int[count],new int[count]};
      for(int i=0;i<count;i++)for(int s=0;s<2;s++)table[s][i]=Convert.ToInt32(translate.Invoke(null,new object[]{Enum.ToObject(constants,i),s==1}));
      serverImages=table;
     }
    } catch(Exception ex){System.Diagnostics.Trace.WriteLine("RDCMan theme: server image mapping unavailable: "+ex.Message);}
   }
   var map=serverImages[selected?1:0];
   return image>=0 && image<map.Length?map[image]:image;
  }
  // The same nodes get a bold label. RDCMan sets no NodeFont on its tree, so
  // only fonts created here are replaced or removed. They are not disposed:
  // a node may still hold an older one until the next refresh, and a new one
  // is made only when the tree font changes (e.g. a DPI change).
  static System.Drawing.Font boldBase,boldFont;
  static readonly HashSet<System.Drawing.Font> boldFonts=new HashSet<System.Drawing.Font>();
  static System.Drawing.Font BoldFont(TreeView tree) {
   if(boldFont==null || !ReferenceEquals(boldBase,tree.Font)){boldBase=tree.Font;boldFont=new System.Drawing.Font(tree.Font,System.Drawing.FontStyle.Bold);boldFonts.Add(boldFont);}
   return boldFont;
  }
  internal static void ShowSelectedServer(TreeView tree,bool clear) {
   if(tree==null || tree.IsDisposed)return;
   var target=clear || tree.SelectedNode==null?null:ServerOf(tree.SelectedNode);
   var pending=new Stack<TreeNode>();foreach(TreeNode node in tree.Nodes)pending.Push(node);
   while(pending.Count>0) {
    var node=pending.Pop();var server=ServerOf(node);
    if(server!=null) {
     bool selected=target!=null && server==target;
     int index=node.ImageIndex,wanted=ServerImage(index,selected);if(wanted!=index)node.ImageIndex=wanted;
     var font=selected?BoldFont(tree):null;var current=node.NodeFont;
     // NodeFont only invalidates; the native label width is still measured
     // for the old font and bold text would be clipped. Setting Text again
     // sends TVM_SETITEM, which measures the label again.
     if(selected?current!=font:current!=null && boldFonts.Contains(current)){node.NodeFont=font;node.Text=node.Text;}
    }
    foreach(TreeNode child in node.Nodes)pending.Push(child);
   }
  }
  bool serverImagesQueued;
  void QueueServerImages() {
   // Run after RDCMan's own handlers have reset the images and added references.
   var ui=context==null?null:context.MainForm as Control;
   if(stopped || serverImagesQueued || ui==null || ui.IsDisposed || !ui.IsHandleCreated)return;
   serverImagesQueued=true;
   ui.BeginInvoke(new Action(()=>{
    serverImagesQueued=false;
    try{if(!stopped)ShowSelectedServer(context.Tree as TreeView,false);}
    catch(Exception ex){System.Diagnostics.Trace.WriteLine("RDCMan theme server images: "+ex);}
   }));
  }
  void TreeSelectionChanged(object sender,TreeViewEventArgs e) {QueueServerImages();}
  // Separate method: if an RDCMan version lacks the event, the JIT failure is
  // thrown at the call site, where PostLoad and Shutdown catch it.
  [MethodImpl(MethodImplOptions.NoInlining)]
  void WatchConnections(bool watch) {
   if(watch)Server.ConnectionStateChanged+=ConnectionStateChanged;else Server.ConnectionStateChanged-=ConnectionStateChanged;
  }
  void ConnectionStateChanged(ConnectionStateChangedEventArgs e) {QueueServerImages();}
  void BeginObserving() {
   if(stopped)return;
   // The CALLWNDPROC hook only makes dialogs dark earlier. If it cannot be
   // installed, log it and keep theming through the message filter and Idle;
   // a later call (PostLoad after PreLoad) tries the hook again.
   if(dialogHook==IntPtr.Zero) {
    dialogCallback=BeforeDialogActivation;
    var hook=SetWindowsHookEx(4,dialogCallback,IntPtr.Zero,GetCurrentThreadId());
    if(hook==IntPtr.Zero)System.Diagnostics.Trace.WriteLine("RDCMan theme: SetWindowsHookEx(WH_CALLWNDPROC) failed with error "+Marshal.GetLastWin32Error()+"; continuing without the dialog hook.");
    else dialogHook=hook;
   }
   if(observing)return;
   Application.AddMessageFilter(this);Application.Idle+=Idle;
   SystemEvents.UserPreferenceChanged+=PreferenceChanged;
   observing=true;
  }
  IntPtr BeforeDialogActivation(int code,IntPtr window,IntPtr data) {
   // CALLWNDPROC sees synchronous messages before visibility, earlier than
   // CBT activation. Do not depend on queued WM_PAINT or Application.Idle.
   if(code>=0 && !stopped && !preparingDialog) {
    try {
     var message=Marshal.PtrToStructure<CWPSTRUCT>(data);
     ObserveSessionEnd(message);
     if(message.Message==0x111 && message.LParam!=IntPtr.Zero && ((message.WParam.ToInt64()>>16)&0xffff)==0) {
      var dialog=Control.FromHandle(message.Window) as Form;
      if(dialog!=null && Theme.DarkEnabled && !confirmingDialogs.Contains(dialog)) {
       var button=AcceptButtonOf(dialog);
       if(button!=null && button.IsHandleCreated && button.Handle==message.LParam)BatchConfirmation(dialog);
      }
     }
     bool showing=message.Message==0x18 && message.WParam!=IntPtr.Zero;
     if(message.Message==0x46 && message.LParam!=IntPtr.Zero)showing=(Marshal.PtrToStructure<WINDOWPOS>(message.LParam).Flags&0x40)!=0;
     var form=showing?Control.FromHandle(message.Window) as Form:null;
     if(form!=null){preparingDialog=true;try{PrepareDialog(form);Theme.Apply(form);}finally{preparingDialog=false;}}
    }
    // Never propagate a managed exception across the native callback boundary.
    catch(Exception ex){System.Diagnostics.Trace.WriteLine("RDCMan theme dialog hook: "+ex);}
   }
   return CallNextHookEx(dialogHook,code,window,data);
  }
  // Windows asks every top-level window with WM_QUERYENDSESSION before it
  // logs off, restarts or shuts down. WinForms handles that like WM_CLOSE, so
  // RDCMan's exit question would stop the session end until someone answers.
  // Answer it with Yes while the session is ending, and on a normal exit too
  // when the user turned the question off in the menu.
  void ObserveSessionEnd(CWPSTRUCT message) {
   var main=context==null?null:context.MainForm as Control;
   bool toMain=main!=null && main.IsHandleCreated && main.Handle==message.Window;
   if(message.Message==0x11 && toMain)endingSession=true;
   // WM_ENDSESSION with FALSE: the session end was cancelled.
   else if(message.Message==0x16 && toMain && message.WParam==IntPtr.Zero)endingSession=false;
   // EndDialog during WM_INITDIALOG ends the dialog before it is shown.
   else if(message.Message==0x110 && (endingSession || skipExitQuestion) && IsActiveConnectionsQuestion(message.Window))EndDialog(message.Window,new IntPtr(6));
  }
  static bool IsActiveConnectionsQuestion(IntPtr window) {
   var text=new System.Text.StringBuilder(256);
   if(GetClassName(window,text,text.Capacity)==0 || text.ToString()!="#32770")return false;
   text.Clear();GetWindowText(window,text,text.Capacity);
   if(text.ToString()!="RDCMan")return false;
   // 0xFFFF is the MessageBox text control.
   text.Clear();GetDlgItemText(window,0xFFFF,text,text.Capacity);
   return text.ToString()==ActiveConnectionsQuestion;
  }
  // RDCMan dialogs keep their OK button in RdcDialog._acceptButton. Look the
  // field up once per dialog type (UI thread only); null caches "not present".
  static readonly Dictionary<Type,System.Reflection.FieldInfo> acceptFields=new Dictionary<Type,System.Reflection.FieldInfo>();
  internal static Control AcceptButtonOf(Form dialog) {
   var type=dialog.GetType();System.Reflection.FieldInfo field;
   if(!acceptFields.TryGetValue(type,out field)) {
    for(var t=type;t!=null && field==null;t=t.BaseType)field=t.GetField("_acceptButton",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.DeclaredOnly);
    acceptFields[type]=field;
   }
   return field==null?null:field.GetValue(dialog) as Control;
  }
  void BatchConfirmation(Form dialog) {
   double opacity=dialog.Opacity;
   var windows=new List<Control>();
   // WM_SETREDRAW FALSE clears WS_VISIBLE, and WindowFromPoint skips windows
   // that are not visible. Keep the accept button and its parents redrawing so
   // Button.OnMouseUp still finds the button under the pointer and raises Click.
   var hitPath=new HashSet<Control>();for(var c=AcceptButtonOf(dialog);c!=null && c!=dialog;c=c.Parent)hitPath.Add(c);
   Action<Control> collect=null;collect=c=>{if(!(c is Form) && c.IsHandleCreated && c.Visible && !hitPath.Contains(c))windows.Add(c);foreach(Control child in c.Controls)collect(child);};collect(dialog);
   confirmingDialogs.Add(dialog);
   // Validation can switch/resize native tabs and paint synchronously even
   // with child redraw disabled. Keep the closing dialog visually hidden
   // until validation has returned; restore it if validation keeps it open.
   // Opacity must stay above zero: a layered window with alpha 0 is skipped
   // by WindowFromPoint, and Button.OnMouseUp only raises Click when the
   // pointer still hits the button, so OK would never fire on mouse release.
   dialog.Opacity=ConfirmationOpacity;
   foreach(var c in windows){Theme.SuspendPainting(c,true);SendMessage(c.Handle,0xB,IntPtr.Zero,IntPtr.Zero);}
   var dispatcher=context==null?null:context.MainForm as Control;
   try {
    (dispatcher??dialog).BeginInvoke(new Action(()=>{
     try {
      foreach(var c in windows){Theme.SuspendPainting(c,false);if(!c.IsDisposed && c.IsHandleCreated)SendMessage(c.Handle,0xB,new IntPtr(1),IntPtr.Zero);}
      if(!dialog.IsDisposed && dialog.Visible){Theme.Apply(dialog);RedrawWindow(dialog.Handle,IntPtr.Zero,IntPtr.Zero,0x585);}
     }finally{if(!dialog.IsDisposed)dialog.Opacity=opacity;confirmingDialogs.Remove(dialog);}
    }));
   }catch{
    foreach(var c in windows){Theme.SuspendPainting(c,false);if(!c.IsDisposed && c.IsHandleCreated)SendMessage(c.Handle,0xB,new IntPtr(1),IntPtr.Zero);}
    if(!dialog.IsDisposed)dialog.Opacity=opacity;confirmingDialogs.Remove(dialog);throw;
   }
  }
  void PrepareDialog(Form form) {
   // RDCMan builds and focuses its settings tabs in ShownCallback. Keep only
   // those newly opening dialogs transparent until that callback has finished.
   if(!Theme.DarkEnabled || form.GetType().Namespace==null || !form.GetType().Namespace.StartsWith("RDCMan."))return;
   OpeningDialog state;if(openingDialogs.TryGetValue(form,out state))return;
   state=new OpeningDialog{Opacity=form.Opacity};openingDialogs.Add(form,state);
   EventHandler reveal=null;
   reveal=(sender,args)=>{
    form.Shown-=reveal;
    form.BeginInvoke(new Action(()=>{
     if(form.IsDisposed)return;
     try{
      if(!stopped)Theme.Apply(form);
      // Commit child and nonclient paint while still transparent. Merely
      // invalidating after restoring opacity exposed old white button pixels.
      form.Refresh();
      RedrawWindow(form.Handle,IntPtr.Zero,IntPtr.Zero,0x585); // INVALIDATE|ERASE|ALLCHILDREN|UPDATENOW|FRAME
     }
     finally{state.Revealed=true;form.Opacity=state.Opacity;}
    }));
   };
   form.Shown+=reveal;
   try{form.Opacity=0;}catch{form.Shown-=reveal;openingDialogs.Remove(form);throw;}
  }
  public void SetMode(ThemeMode value) {
   mode=value;forget=false;
   bool useDark=value==ThemeMode.Dark || (value==ThemeMode.System && WindowsThemeReader());
   Theme.SetDark(useDark);
   if(menu!=null){light.Checked=value==ThemeMode.Light;dark.Checked=value==ThemeMode.Dark;system.Checked=value==ThemeMode.System;}
   ObserveForms();
  }
  static bool WindowsDark() {
   // GetValue returns null when the key is missing; Convert.ToInt32(null) is 0,
   // which used to mean "dark". Only an explicit DWORD 0 selects dark apps.
   try { var value=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",null);return value is int i && i==0; }
   catch(System.Security.SecurityException){return false;}catch(UnauthorizedAccessException){return false;}catch(System.IO.IOException){return false;}
  }
  // Windows broadcasts WM_SETTINGCHANGE ("ImmersiveColorSet") when the app
  // color mode changes; SystemEvents raises UserPreferenceChanged for it.
  // This replaces polling the registry every 500 ms.
  void PreferenceChanged(object sender,UserPreferenceChangedEventArgs e) {
   var ui=context==null?null:context.MainForm as Control;
   if(ui!=null && !ui.IsDisposed && ui.IsHandleCreated && ui.InvokeRequired){ui.BeginInvoke(new Action(RefreshSystemTheme));return;}
   RefreshSystemTheme();
  }
  void RefreshSystemTheme() {
   if(stopped || mode!=ThemeMode.System)return;
   bool useDark=WindowsThemeReader();
   if(useDark!=Theme.DarkEnabled){Theme.SetDark(useDark);ObserveForms();}
  }
  void Idle(object sender,EventArgs e) {if(!stopped)ObserveForms();}
  void ObserveForms() {
   if(context!=null && context.MainForm is Control)Theme.Observe((Control)context.MainForm);
   var forms=new List<Form>();foreach(Form form in Application.OpenForms)forms.Add(form);
   foreach(var form in forms)Theme.Observe(form);
  }
  public bool PreFilterMessage(ref Message message) {
   // An exception here would escape into RDCMan's message loop. Log it and
   // always let the message through.
   try{ObserveMessage(message);}
   catch(Exception ex){System.Diagnostics.Trace.WriteLine("RDCMan theme message filter: "+ex);}
   return false;
  }
  void ObserveMessage(Message message) {
   // WinForms Button.OnMouseUp can call OnClick without a native BN_CLICKED.
   // Start the paint batch before dispatching mouse/keyboard confirmation.
   if(!stopped && Theme.DarkEnabled && (message.Msg==0x202 || message.Msg==0x100 || message.Msg==0x101)) {
    var control=Control.FromHandle(message.HWnd);
    var dialog=control==null?null:control.FindForm();
    if(dialog!=null && !confirmingDialogs.Contains(dialog)) {
     var accept=AcceptButtonOf(dialog);
     var key=(Keys)message.WParam.ToInt32();
     // The button keeps the mouse capture, so it also gets the release after
     // the pointer left it. Like Button.OnMouseUp, only a release over the
     // button clicks; otherwise the batch would just blink the dialog.
     long position=message.LParam.ToInt64();
     bool mouse=message.Msg==0x202 && control==accept && accept.ClientRectangle.Contains((short)(position&0xffff),(short)((position>>16)&0xffff));
     // Enter confirms only when it reaches the accept button: a multiline text
     // box inserts a newline, another focused button (Cancel, Add...) clicks
     // itself instead of OK, and an open drop-down list only closes.
     bool enterAccepts=!(control is TextBoxBase && ((TextBoxBase)control).Multiline) && !(control is IButtonControl && control!=accept) && !(control is ComboBox && ((ComboBox)control).DroppedDown);
     bool keyboard=(message.Msg==0x101 && key==Keys.Space && control==accept) || (message.Msg==0x100 && key==Keys.Enter && enterAccepts);
     if(accept!=null && accept.Enabled && (mouse || keyboard))BatchConfirmation(dialog);
    }
   }
   if(!stopped && message.Msg==0xF){var c=Control.FromHandle(message.HWnd);if(c!=null && !(c is AxHost)){var form=c.FindForm();if(form!=null)Theme.Observe(form);}}
  }
  public void SetSkipExitQuestion(bool value) {
   skipExitQuestion=value;
   if(skipExit!=null)skipExit.Checked=value;
  }
  void DisableForRemoval(object sender,EventArgs e) {
   SetMode(ThemeMode.Light);SetSkipExitQuestion(false);forget=true;
   var text=UiText.For(System.Globalization.CultureInfo.CurrentUICulture);
   MessageBox.Show((context.MainForm as Control),text.RemoveMessage,text.RemoveTitle,MessageBoxButtons.OK,MessageBoxIcon.Information);
  }
  public XmlNode SaveSettings() {
   if(forget)return null;
   var doc=new XmlDocument();var element=doc.CreateElement("theme");element.SetAttribute("mode",mode.ToString());
   if(skipExitQuestion)element.SetAttribute("skipExitQuestion","true");
   return element;
  }
  public void Shutdown() {
   if(stopped)return;stopped=true;
   if(dialogHook!=IntPtr.Zero){UnhookWindowsHookEx(dialogHook);dialogHook=IntPtr.Zero;}
   // SystemEvents is static; unsubscribe so it does not keep the plugin alive.
   if(observing)SystemEvents.UserPreferenceChanged-=PreferenceChanged;
   Application.Idle-=Idle;Application.RemoveMessageFilter(this);
   if(started) {
    var tree=context==null?null:context.Tree as TreeView;
    try{WatchConnections(false);}catch(Exception){}
    if(tree!=null){tree.AfterSelect-=TreeSelectionChanged;try{ShowSelectedServer(tree,true);}catch(Exception ex){System.Diagnostics.Trace.WriteLine("RDCMan theme server images: "+ex.Message);}}
   }
   Theme.SetDark(false);
   if(menu!=null){if(menu.Owner!=null)menu.Owner.Items.Remove(menu);menu.Dispose();}
  }
  public void OnContextMenu(ContextMenuStrip strip,RdcTreeNode node) {Theme.Apply(strip);}
  public void OnUndockServer(IUndockedServerForm form) {var control=form as Control;if(control!=null)Theme.Apply(control);}
  public void OnDockServer(ServerBase server) {ObserveForms();}
 }
}




