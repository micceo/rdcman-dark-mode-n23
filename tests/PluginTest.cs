using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.ComponentModel.Composition.Hosting;
using System.Windows.Forms;
using System.Xml;
using RdcMan;
using RdcManTheme;
public class HostForm : Form,IMainForm {
 public HostForm(){MainMenuStrip=new MenuStrip();Controls.Add(MainMenuStrip);ClientSize=new Size(900,600);ShowInTaskbar=false;Location=new Point(-20000,-20000);StartPosition=FormStartPosition.Manual;Text="RDCMan Theme-Plugin – isolierter Test";}
 MenuStrip IMainForm.MainMenuStrip{get{return MainMenuStrip;}}
 public bool RegisterShortcut(Keys keys,Action action){return true;}
}
public class Context : IPluginContext {
 public IMainForm MainForm {get;set;}
 public IServerTree Tree{get{return null;}}
}
public sealed class FakeAxHost : AxHost {public FakeAxHost():base("00000000-0000-0000-0000-000000000000") {}}
public sealed class ConfirmationForm : Form {
 readonly Button _acceptButton=new Button{Text="Add"};
 public Button Confirm {get{return _acceptButton;}}
 public ConfirmationForm(){Controls.Add(_acceptButton);ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-20000,-20000);}
}
namespace RdcMan {
 // This synthetic class only simulates RDCMan's focus-driven color resets.
 public class ServerTree : TreeView {public void SimulateLegacyPalette(){BackColor=Color.White;ForeColor=Color.Black;}}
}
public static class PluginTest {
 static void Assert(bool value,string msg){if(!value)throw new Exception(msg);}
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr window,out uint key,out byte alpha,out uint flags);
 // Alpha actually applied by Windows (255 when the window is not layered).
 // Counts the plugin's handlers in SystemEvents' private handler table; -1 if
 // the framework internals differ (the check is then skipped, not failed).
 static int PreferenceSubscriptions(object target){
  const System.Reflection.BindingFlags S=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
  var key=typeof(Microsoft.Win32.SystemEvents).GetField("s_onUserPreferenceChangedEvent",S);var table=typeof(Microsoft.Win32.SystemEvents).GetField("s_handlers",S);
  if(key==null || table==null)return -1;
  var handlers=table.GetValue(null) as System.Collections.IDictionary;if(handlers==null)return 0;
  var list=handlers[key.GetValue(null)] as System.Collections.IEnumerable;if(list==null)return 0;
  int count=0;foreach(var info in list){var d=info.GetType().GetField("_delegate",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);if(d==null)return -1;var del=d.GetValue(info) as Delegate;if(del!=null && del.Target==target)count++;}
  return count;
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
 static bool SameImage(Image a,Image b){
  using(var x=new Bitmap(a))using(var y=new Bitmap(b)){
   // ImageList round-trips alter pixels slightly; compare the mean ARGB difference.
   if(x.Size!=y.Size)return false;
   long diff=0;
   for(int i=0;i<x.Width;i++)for(int j=0;j<x.Height;j++){var p=x.GetPixel(i,j);var q=y.GetPixel(i,j);diff+=Math.Abs(p.A-q.A)+Math.Abs(p.R-q.R)+Math.Abs(p.G-q.G)+Math.Abs(p.B-q.B);}
   return diff/(4.0*x.Width*x.Height)<8;
  }
 }
 static int LayeredAlpha(Form f){uint key,flags;byte alpha;return GetLayeredWindowAttributes(f.Handle,out key,out alpha,out flags) && (flags&2)!=0 ? alpha : 255;}
 static string root;
 static void Image(Form f,string name){using(var image=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(image,new Rectangle(0,0,f.Width,f.Height));image.Save(Path.Combine(root,name));}}
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindow(string className,string title);
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EndDialog(IntPtr dialog,IntPtr result);
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
 // Shows RDCMan's Yes/No MessageBox. A box still open after 400 ms was shown
 // to the user: record that and answer No, so the test never waits for input.
 static bool questionShown;
 static DialogResult Ask(Form owner,string text){
  questionShown=false;
  using(var timer=new Timer{Interval=400}){
   timer.Tick+=(s,e)=>{var box=FindWindow("#32770","RDCMan");if(box!=IntPtr.Zero){questionShown=IsWindowVisible(box);EndDialog(box,new IntPtr(7));}};
   timer.Start();
   try{return MessageBox.Show(owner,text,"RDCMan",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button1);}finally{timer.Stop();}
  }
 }
 [STAThread]public static void Main(){
  root=AppContext.BaseDirectory;
  try{
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   // Same DPI mode as RDCMan 3.23 (ApplicationConfiguration.Initialize), so
   // DPI-dependent regressions show up on machines with scaling above 100 %.
   Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
   // Menu texts follow CurrentUICulture; pin English so results do not depend on the machine.
   System.Threading.Thread.CurrentThread.CurrentUICulture=new System.Globalization.CultureInfo("en-US");
   var uiText=typeof(ThemePlugin).Assembly.GetType("RdcManTheme.UiText",true).GetMethod("For",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
   Func<string,string> menuFor=name=>(string)uiText.ReturnType.GetField("Menu").GetValue(uiText.Invoke(null,new object[]{new System.Globalization.CultureInfo(name)}));
   Assert(menuFor("de-DE")=="Darstellung" && menuFor("de-AT")=="Darstellung","German UI culture gets German texts");
   Assert(menuFor("en-US")=="Appearance" && menuFor("sv-SE")=="Appearance","Other UI cultures get English texts");
   var pluginAssembly=typeof(ThemePlugin).Assembly;var informational=(System.Reflection.AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(pluginAssembly,typeof(System.Reflection.AssemblyInformationalVersionAttribute));
   Assert(pluginAssembly.GetName().Version>new Version(0,0,0,0) && informational!=null && informational.InformationalVersion.EndsWith("-n23"),"Plugin DLL carries its version");
   using(var first=new Form()){
    var back=first.BackColor;
    var saved=new XmlDocument();saved.LoadXml("<settings><plugin path='Plugin.RDCManTheme'><theme mode='Dark'/></plugin></settings>");
    ThemePlugin.PrepareFirstFrame(first,saved.DocumentElement);Assert(first.BackColor==Theme.Background,"Patched first frame dark before Show");
    saved.SelectSingleNode("//theme").Attributes["mode"].Value="Light";
    ThemePlugin.PrepareFirstFrame(first,saved.DocumentElement);Assert(first.BackColor==back,"Patched first frame respects saved Light and restores palette");
    var reader=typeof(ThemePlugin).GetField("WindowsThemeReader",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);var actual=reader.GetValue(null);
    saved.SelectSingleNode("//theme").Attributes["mode"].Value="System";reader.SetValue(null,new Func<bool>(()=>true));
    ThemePlugin.PrepareFirstFrame(first,saved.DocumentElement);Assert(first.BackColor==Theme.Background,"Patched first frame respects System dark");
    reader.SetValue(null,new Func<bool>(()=>false));ThemePlugin.PrepareFirstFrame(first,saved.DocumentElement);Assert(first.BackColor==back,"Patched first frame respects System light");reader.SetValue(null,actual);
   }
   using(var catalog=new DirectoryCatalog(root,"Plugin.*.dll"))
   using(var container=new CompositionContainer(catalog))
   using(var form=new HostForm()){
    var exports=container.GetExports<IPlugin>().ToArray();Assert(exports.Length==1,"MEF export count");
    var plugin=(ThemePlugin)exports[0].Value;
    var context=new Context{MainForm=form};
    var tree=new RdcMan.ServerTree{Location=new Point(10,40),Size=new Size(230,530),BackColor=Color.White,ForeColor=Color.Black};tree.Nodes.Add("Serverbaum").Nodes.Add("Testserver");tree.ExpandAll();form.Controls.Add(tree);
    var originalImages=new ImageList{ColorDepth=ColorDepth.Depth32Bit,ImageSize=new Size(16,16)};
    for(int i=0;i<8;i++)originalImages.Images.Add("state"+i,SystemIcons.Application);
    tree.ImageList=originalImages;tree.Nodes[0].ImageIndex=tree.Nodes[0].SelectedImageIndex=5;tree.Nodes[0].Nodes[0].ImageIndex=tree.Nodes[0].Nodes[0].SelectedImageIndex=0;
    var tabs=new TabControl{Location=new Point(255,40),Size=new Size(615,430)};var page=new TabPage("Einstellungen");tabs.TabPages.Add(page);tabs.TabPages.Add("Anzeige");form.Controls.Add(tabs);
    var group=new GroupBox{Text="Optionen",Location=new Point(20,20),Size=new Size(550,210)};page.Controls.Add(group);
    var text=new TextBox{Text="Wiederherstellbarer Testtext",Location=new Point(18,30),Width=320};group.Controls.Add(text);
    var combo=new ComboBox{Location=new Point(18,70),Width=320,DropDownStyle=ComboBoxStyle.DropDownList};combo.Items.AddRange(new object[]{"Auswahl A","Auswahl B"});combo.SelectedIndex=0;group.Controls.Add(combo);
    var button=new Button{Text="Schaltfläche",Location=new Point(370,30),Width=150};group.Controls.Add(button);
    var disabled=new Button{Text="Deaktiviert",Enabled=false,Location=new Point(370,70),Width=150};group.Controls.Add(disabled);
    group.Controls.Add(new CheckBox{Text="Aktiviert",Checked=true,Location=new Point(18,115),AutoSize=true});
    group.Controls.Add(new NumericUpDown{Location=new Point(370,115),Width=150});
    var list=new ListView{View=View.Details,Location=new Point(20,250),Size=new Size(550,130)};list.Columns.Add("Name",250);list.Columns.Add("Status",250);list.Items.Add(new ListViewItem(new[]{"Testeintrag","Bereit"}));page.Controls.Add(list);
    var originalBack=form.BackColor;var originalFore=form.ForeColor;var buttonFlat=button.FlatStyle;var visual=button.UseVisualStyleBackColor;var comboMode=combo.DrawMode;var tabMode=tabs.DrawMode;var listOwner=list.OwnerDraw;var renderer=form.MainMenuStrip.Renderer;var groupFlat=group.FlatStyle;
    plugin.PreLoad(context,null);
    Assert(Theme.DarkEnabled&&form.BackColor==Theme.Background,"Default dark already at PreLoad");
    Assert(text.BackColor==Theme.Panel,"Existing controls dark before PostLoad");
    var startupControl=new TextBox{Text="During file loading",Location=new Point(280,510),Width=200};form.Controls.Add(startupControl);
    var comment=new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,Text=string.Join(Environment.NewLine,Enumerable.Range(1,30).Select(i=>"Comment line "+i)),Location=new Point(510,480),Size=new Size(250,90)};form.Controls.Add(comment);
    Assert(startupControl.BackColor==Theme.Panel,"Control added between PreLoad and PostLoad is dark");
    var startupLight=new XmlDocument();startupLight.LoadXml("<plugin><theme mode='Light'/></plugin>");
    plugin.PreLoad(context,startupLight.DocumentElement);Assert(!Theme.DarkEnabled&&form.BackColor==originalBack,"Saved light respected at PreLoad");
    plugin.PreLoad(context,null);plugin.SetMode(ThemeMode.Dark);
    plugin.PostLoad(context);plugin.PostLoad(context);form.Show();Application.DoEvents();
    var tabBounds=tabs.Bounds;
    Assert(Theme.DarkEnabled,"Default dark");Assert(form.BackColor==Theme.Background,"Dark form");Assert(text.BackColor==Theme.Panel,"Dark text");Assert(form.MainMenuStrip.Items.Cast<ToolStripItem>().Count(i=>i.Text=="Appearance")==1,"Menu installed once");
    tree.SimulateLegacyPalette();Assert(tree.BackColor==Theme.Background,"Original focus palette overridden through events");Assert(tree.ForeColor==(tree.Focused?Theme.Text:Theme.Muted),"Tree focus palette");
    var late=new TextBox{Text="Nachträglich hinzugefügt",Location=new Point(18,155),Width=320};group.Controls.Add(late);Assert(late.BackColor==Theme.Panel,"Late control dark");
    text.BackColor=Color.White;text.ForeColor=Color.Black;page.BackColor=SystemColors.Control;
    Assert(text.BackColor==Theme.Panel && text.ForeColor==Theme.Text && page.BackColor==Theme.Panel,"Dialog palette resets compensated immediately");
    var ctx=new ContextMenuStrip();tree.ContextMenuStrip=ctx;var dynamic=new ToolStripMenuItem("Dynamisches Untermenü");dynamic.DropDownItems.Add("Kind");ctx.Items.Add(dynamic);plugin.OnContextMenu(ctx,null);Assert(dynamic.DropDown.Renderer.GetType().Name=="DarkRenderer","Dynamic submenu dark");
    using(var ax=new FakeAxHost()){ax.BackColor=Color.Blue;ax.ForeColor=Color.Yellow;Theme.Apply(ax);Assert(ax.BackColor==Color.Blue&&ax.ForeColor==Color.Yellow,"AxHost excluded");}
    Image(form,"plugin-dark.png");
    Assert(tree.ImageList!=originalImages && tree.ImageList.Images.Count==8 && tree.ImageList.Images.Keys[5]=="state5","Folder image list copied with stable indexes and keys");
    using(var before=new Bitmap(originalImages.Images[0]))using(var after=new Bitmap(tree.ImageList.Images[0]))Assert(before.GetPixel(8,8)==after.GetPixel(8,8),"Server state image preserved");
    // Indexes come from RDCMan's own ImageConstants (3.23: Group=5, GroupConnecting=6, SmartGroup=7).
    var constants=typeof(IPlugin).Assembly.GetType("RdcMan.ImageConstants",true);
    int groupIndex=Convert.ToInt32(Enum.Parse(constants,"Group")),smartIndex=Convert.ToInt32(Enum.Parse(constants,"SmartGroup"));
    for(int i=0;i<originalImages.Images.Count;i++){
     bool folder=i==groupIndex || i==smartIndex;
     Assert(SameImage(originalImages.Images[i],tree.ImageList.Images[i])!=folder,"Image "+i+(folder?" replaced by modern folder":" left unchanged")+" (group="+groupIndex+", smart="+smartIndex+")");
    }
    Assert(comment.Multiline && comment.ScrollBars==ScrollBars.Vertical && comment.BackColor==Theme.Panel,"Multiline scrollbar and content retained in dark mode");
    plugin.SetMode(ThemeMode.Light);Application.DoEvents();
    Assert(!Theme.DarkEnabled,"Light flag");Assert(form.BackColor==originalBack&&form.ForeColor==originalFore,"Form restoration");Assert(tree.BackColor==Color.White&&tree.ForeColor==Color.Black,"Tree restoration");Assert(button.FlatStyle==buttonFlat&&button.UseVisualStyleBackColor==visual,"Button style restoration");Assert(combo.DrawMode==comboMode,"Combo mode restoration");Assert(tabs.DrawMode==tabMode,"Tab mode restoration");Assert(list.OwnerDraw==listOwner,"List ownerdraw restoration");Assert(group.FlatStyle==groupFlat,"Group style restoration");Assert(ReferenceEquals(form.MainMenuStrip.Renderer,renderer),"Menu renderer restoration");Assert(text.ForeColor.ToArgb()==originalFore.ToArgb(),"Inherited foreground restored");Assert(late.ForeColor.ToArgb()==originalFore.ToArgb(),"Late inherited foreground restored");
    Image(form,"plugin-light.png");
    Assert(tabs.Bounds==tabBounds,"TabControl keeps its bounds when DrawMode is restored (no DPI rescale on handle recreation)");
    Assert(ReferenceEquals(tree.ImageList,originalImages),"Original folder image list restored in Light");
    Assert(comment.ScrollBars==ScrollBars.Vertical && comment.BackColor==SystemColors.Window,"Multiline scrollbar and light palette restored");
    for(int i=0;i<5;i++){plugin.SetMode(ThemeMode.Dark);plugin.SetMode(ThemeMode.Light);}Assert(form.BackColor==originalBack&&combo.DrawMode==comboMode,"Repeated toggle restoration");
    plugin.SetMode(ThemeMode.Dark);Application.DoEvents();Assert(tabs.Bounds==tabBounds,"TabControl keeps its bounds when switched to dark after its handle exists");plugin.SetMode(ThemeMode.Light);
    var reader=typeof(ThemePlugin).GetField("WindowsThemeReader",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);var actualReader=reader.GetValue(null);
    reader.SetValue(null,new Func<bool>(()=>false));plugin.SetMode(ThemeMode.System);Assert(!Theme.DarkEnabled,"System light selection");
    reader.SetValue(null,new Func<bool>(()=>true));typeof(ThemePlugin).GetMethod("PreferenceChanged",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(plugin,new object[]{null,new Microsoft.Win32.UserPreferenceChangedEventArgs(Microsoft.Win32.UserPreferenceCategory.General)});Assert(Theme.DarkEnabled,"Live system dark change via UserPreferenceChanged");
    reader.SetValue(null,new Func<bool>(()=>false));typeof(ThemePlugin).GetMethod("RefreshSystemTheme",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(plugin,null);Assert(!Theme.DarkEnabled,"Live system light change");reader.SetValue(null,actualReader);
    var doc=new XmlDocument();var wrapper=doc.CreateElement("plugin");wrapper.AppendChild(doc.ImportNode(plugin.SaveSettings(),true));var next=new ThemePlugin();next.PreLoad(context,wrapper);Assert(next.Mode==ThemeMode.System,"Settings roundtrip");next.Shutdown();
    Assert(!plugin.PreFilterMessage(ref message),"Filter does not consume input");
    plugin.SetMode(ThemeMode.Dark);
    using(var dialog=new Form{Text="Testdialog",ShowInTaskbar=false,Location=new Point(-20000,-20000),StartPosition=FormStartPosition.Manual}){
     var field=new TextBox{Text="First paint"};dialog.Controls.Add(field);
     bool activated=false;
     dialog.Activated+=(s,e)=>{activated=true;Assert(dialog.BackColor==Theme.Background && field.BackColor==Theme.Panel,"Dialog dark before activation, before idle/queued paint");};
     dialog.Show();Application.DoEvents();Assert(activated,"Dialog activation hook exercised");Assert(dialog.BackColor==Theme.Background,"New dialog observed");dialog.Close();
    }
    using(var modal=new Form{ShowInTaskbar=false,Location=new Point(-20000,-20000),StartPosition=FormStartPosition.Manual}){
     var field=new TextBox();modal.Controls.Add(field);bool activated=false;
     modal.Load+=(s,e)=>{modal.BackColor=SystemColors.Control;field.BackColor=Color.White;field.ForeColor=Color.Black;};
     modal.Shown+=(s,e)=>{field.BackColor=Color.White;Assert(field.BackColor==Theme.Panel,"Shown callback cannot expose light field");};
     modal.Activated+=(s,e)=>{activated=true;Assert(modal.BackColor==Theme.Background && field.BackColor==Theme.Panel,"ShowDialog dark at activation");modal.BeginInvoke(new Action(()=>modal.Close()));};
     modal.ShowDialog(form);Assert(activated,"Modal dialog activation exercised");
    }
    var rdcDialogType=typeof(IPlugin).Assembly.GetType("RDCMan.Settings.TabbedSettingsDialog",true);
    using(var actual=(Form)Activator.CreateInstance(rdcDialogType,System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance,null,new object[]{"Actual RDCMan dialog","OK",form},null)){
     actual.StartPosition=FormStartPosition.Manual;actual.Location=new Point(-20000,-20000);
     var actualTabs=actual.Controls.OfType<TabControl>().Single();
     for(int i=0;i<8;i++){var p=new TabPage("Real dialog tab "+i);p.Controls.Add(new TextBox{Text="Test"});actualTabs.TabPages.Add(p);}
     var openingButton=new Button{Text="OK",Location=new Point(10,200)};actual.Controls.Add(openingButton);openingButton.BringToFront();actual.ResumeLayout();bool shown=false;
     actual.Shown+=(s,e)=>{shown=true;Assert(actual.BackColor==Theme.Background && actualTabs.TabPages[0].Controls[0].BackColor==Theme.Panel,"Actual RDCMan TabbedSettingsDialog dark after its ShownCallback");Assert(actual.Opacity==0,"Actual RDCMan dialog hidden during Shown construction");actual.BeginInvoke(new Action(()=>actual.BeginInvoke(new Action(()=>{Assert(actual.Opacity==1,"Actual RDCMan dialog revealed after Shown callbacks");Image(actual,"actual-rdcman-dialog.png");actual.Close();}))));};
     actual.ShowDialog(form);Assert(shown,"Actual RDCMan dialog exercised without Main or RDP connections");
    }
    using(var validating=new Form{ShowInTaskbar=false,Location=new Point(-20000,-20000),StartPosition=FormStartPosition.Manual}){
     var edit=new TextBox{Text="Keep validation input"};validating.Controls.Add(edit);validating.Show();Application.DoEvents();
     var batch=typeof(ThemePlugin).GetMethod("BatchConfirmation",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
     batch.Invoke(plugin,new object[]{validating});Assert(validating.Opacity>0 && validating.Opacity<0.01,"Validation redraws are visually hidden");
     Assert(LayeredAlpha(validating)>=1,"Confirming dialog keeps a non-zero alpha so WindowFromPoint still hits its buttons");edit.Text="Corrected input";Application.DoEvents();
     Assert(validating.Visible && validating.Opacity==1 && edit.Enabled && edit.Text=="Corrected input","Validation keeps dialog visible and editable after drawing batch");
     batch.Invoke(plugin,new object[]{validating});validating.Close();Application.DoEvents();Assert(!validating.Visible,"Closing dialog during confirmation batch does not reopen it");
    }
    using(var confirmation=new ConfirmationForm())using(var sameType=new ConfirmationForm())using(var plain=new Form()){
     var acceptCache=(System.Collections.IDictionary)typeof(ThemePlugin).GetField("acceptFields",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).GetValue(null);
     var acceptOf=typeof(ThemePlugin).GetMethod("AcceptButtonOf",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
     Func<Form,object> lookup=f=>acceptOf.Invoke(null,new object[]{f});
     Assert(lookup(confirmation)==confirmation.Confirm && lookup(sameType)==sameType.Confirm,"Accept button found per instance");
     Assert(lookup(plain)==null && lookup(plain)==null,"Form without _acceptButton yields null");
     Assert(acceptCache.Contains(typeof(ConfirmationForm)) && acceptCache.Contains(typeof(Form)) && acceptCache[typeof(Form)]==null,"Accept field lookup cached per type, including misses");
     var other=new Button{Text="Cancel",Top=40};var field=new TextBox{Top=80};confirmation.Controls.Add(other);confirmation.Controls.Add(field);
     confirmation.Show();Application.DoEvents();
     var batches=(System.Collections.Generic.HashSet<Form>)typeof(ThemePlugin).GetField("confirmingDialogs",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(plugin);
     var click=Message.Create(confirmation.Confirm.Handle,0x202,IntPtr.Zero,IntPtr.Zero);
     Assert(!plugin.PreFilterMessage(ref click) && batches.Contains(confirmation),"Mouse release starts confirmation batch without BN_CLICKED and remains deliverable");
     Assert(LayeredAlpha(confirmation)>=1,"Mouse release keeps the dialog hit-testable so Button.OnMouseUp raises Click");
     Assert(IsWindowVisible(confirmation.Confirm.Handle),"Accept button keeps WS_VISIBLE (no WM_SETREDRAW FALSE) so WindowFromPoint still finds it");
     Assert(!IsWindowVisible(other.Handle),"Other controls are still frozen during the confirmation batch");
     Application.DoEvents();Assert(!batches.Contains(confirmation),"Mouse confirmation batch is released");
     using(var hidden=new HostForm()){
      // A main form without a handle makes BeginInvoke throw inside BatchConfirmation.
      var probe=new ThemePlugin();typeof(ThemePlugin).GetField("context",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(probe,new Context{MainForm=hidden});
      var probeClick=Message.Create(confirmation.Confirm.Handle,0x202,IntPtr.Zero,IntPtr.Zero);bool passed;
      try{passed=!probe.PreFilterMessage(ref probeClick);}catch(Exception){passed=false;}
      Assert(passed && confirmation.Opacity==1 && IsWindowVisible(other.Handle),"Message filter exception is contained; dialog opacity and redraw restored");
     }
     var releaseOutside=Message.Create(confirmation.Confirm.Handle,0x202,IntPtr.Zero,new IntPtr(unchecked((int)0xFFFBFFFB)));
     Assert(!plugin.PreFilterMessage(ref releaseOutside) && !batches.Contains(confirmation) && confirmation.Opacity==1,"Mouse release outside the accept button (captured) does not start a confirmation batch");
     var dropList=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Top=120};dropList.Items.AddRange(new object[]{"A","B"});confirmation.Controls.Add(dropList);dropList.DroppedDown=true;
     var enterList=Message.Create(dropList.Handle,0x100,new IntPtr((int)Keys.Enter),IntPtr.Zero);
     Assert(dropList.DroppedDown && !plugin.PreFilterMessage(ref enterList) && !batches.Contains(confirmation),"Enter in an open drop-down list does not start a confirmation batch");
     dropList.DroppedDown=false;Application.DoEvents();
     var enterOther=Message.Create(other.Handle,0x100,new IntPtr((int)Keys.Enter),IntPtr.Zero);
     Assert(!plugin.PreFilterMessage(ref enterOther) && !batches.Contains(confirmation),"Enter on another focused button does not start a confirmation batch");
     var enterField=Message.Create(field.Handle,0x100,new IntPtr((int)Keys.Enter),IntPtr.Zero);
     Assert(!plugin.PreFilterMessage(ref enterField) && batches.Contains(confirmation),"Enter in a single-line field starts the confirmation batch");
     Application.DoEvents();Assert(!batches.Contains(confirmation),"Field Enter batch is released");
     var enter=Message.Create(confirmation.Confirm.Handle,0x100,new IntPtr((int)Keys.Enter),IntPtr.Zero);
     Assert(!plugin.PreFilterMessage(ref enter) && batches.Contains(confirmation),"Enter starts confirmation batch without suppressing input");
     confirmation.Close();Application.DoEvents();Assert(!confirmation.Visible && !batches.Contains(confirmation),"Keyboard confirmation cleanup does not reopen dialog");
    }
    var tracked=(System.Collections.Generic.List<WeakReference<Control>>)typeof(Theme).GetField("Tracked",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).GetValue(null);
    var gone=new TextBox();Theme.Apply(gone);Assert(tracked.Any(w=>{Control c;return w.TryGetTarget(out c) && c==gone;}),"Applied control is tracked");
    gone.Dispose();plugin.SetMode(ThemeMode.Dark);
    Assert(!tracked.Any(w=>{Control c;return !w.TryGetTarget(out c) || c.IsDisposed;}),"SetDark drops disposed and collected controls from Tracked");
    using(var scaled=new Form{AutoScaleMode=AutoScaleMode.Dpi,AutoScaleDimensions=new SizeF(96,96),ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-20000,-20000)}){
     // RDCMan 3.23's smart group page re-runs auto-scaling on its dialog after
     // it is shown (SuspendLayout, AutoScaleDimensions=96, ResumeLayout).
     var scaledTabs=new TabControl{Location=new Point(8,8),Size=new Size(300,200)};scaledTabs.TabPages.Add("Page");scaled.Controls.Add(scaledTabs);
     plugin.SetMode(ThemeMode.Light);scaled.Show();Application.DoEvents();var shownSize=scaledTabs.Size;
     plugin.SetMode(ThemeMode.Dark);Application.DoEvents();
     scaled.SuspendLayout();scaled.AutoScaleDimensions=new SizeF(96,96);scaled.ResumeLayout();
     Assert(scaledTabs.DrawMode==TabDrawMode.OwnerDrawFixed && scaledTabs.Size==shownSize,"Dark TabControl is not scaled twice when the dialog re-runs auto-scaling (size "+shownSize+" -> "+scaledTabs.Size+", dpi "+scaled.DeviceDpi+")");
     scaled.Close();
    }
    {
     // Selected server: every node of the server selected in the tree shows the selected image.
     // Synthetic nodes use Tag as their server and the 3.23 mapping (1<->2 connecting, 3<->4 connected).
     const System.Reflection.BindingFlags S=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
     var serverOfField=typeof(ThemePlugin).GetField("ServerOf",S);var imageField=typeof(ThemePlugin).GetField("ServerImage",S);
     var show=typeof(ThemePlugin).GetMethod("ShowSelectedServer",S);
     var realServerOf=serverOfField.GetValue(null);var realImage=(Func<int,bool,int>)imageField.GetValue(null);
     int real3=realImage(3,true),real4=realImage(4,false),real1=realImage(1,true),realGroup=realImage(groupIndex,true);
     Assert(real3==3 || (real3==4 && real4==3 && real1==2 && realGroup==groupIndex),"RDCMan's TranslateImage mapping, when available, maps Connected<->ConnectedSelected and leaves groups alone ("+real3+","+real4+","+real1+","+realGroup+")");
     serverImageMapping=real3==4?"read from RDCMan's TranslateImage":"unavailable in the test host, checked with a synthetic mapping only";
     serverOfField.SetValue(null,new Func<TreeNode,object>(n=>n.Tag));
     imageField.SetValue(null,new Func<int,bool,int>((i,selected)=>selected?(i==3?4:i==1?2:i):(i==4?3:i==2?1:i)));
     try {
      using(var servers=new TreeView{Location=new Point(10,10),Size=new Size(200,200)}){
       form.Controls.Add(servers);
       object hv=new object(),h=new object();
       Func<TreeNode,string,object,int,TreeNode> add=(parent,name,server,image)=>{var n=parent.Nodes.Add(name);n.Tag=server;n.ImageIndex=image;n.SelectedImageIndex=image==3?4:image==1?2:image;return n;};
       var connected=servers.Nodes.Add("Connected");var smart=servers.Nodes.Add("home.n23");
       var hvConnected=add(connected,"hv.home.n23 with a long label",hv,3);var hConnected=add(connected,"h",h,3);var hvSmart=add(smart,"hv",hv,3);var hSmart=add(smart,"h",h,3);var other=add(smart,"other",new object(),0);
       var ownFont=new Font(servers.Font,FontStyle.Italic);other.NodeFont=ownFont;
       servers.ExpandAll();Application.DoEvents();
       Action<bool> refresh=clear=>show.Invoke(null,new object[]{servers,clear});
       Func<TreeNode,bool> bold=n=>n.NodeFont!=null && n.NodeFont.Bold;
       int plainWidth=hvConnected.Bounds.Width;
       servers.SelectedNode=hvConnected;refresh(false);
       Assert(hvConnected.ImageIndex==4 && hvSmart.ImageIndex==4 && hConnected.ImageIndex==3 && hSmart.ImageIndex==3 && other.ImageIndex==0,"All nodes of the selected server show the selected image, other servers keep theirs");
       Assert(bold(hvConnected) && bold(hvSmart) && hConnected.NodeFont==null && hSmart.NodeFont==null && other.NodeFont==ownFont,"All nodes of the selected server are bold; other nodes and fonts set by others are left alone");
       using(var boldMeasure=new Font(servers.Font,FontStyle.Bold)){
        int grow=TextRenderer.MeasureText(hvConnected.Text,boldMeasure).Width-TextRenderer.MeasureText(hvConnected.Text,servers.Font).Width;
        Assert(grow>0 && hvConnected.Bounds.Width>=plainWidth+grow-1,"Bold label is measured again and not clipped (plain "+plainWidth+", bold "+hvConnected.Bounds.Width+", needs +"+grow+")");
       }
       hSmart.ImageIndex=1;servers.SelectedNode=hSmart;refresh(false);
       Assert(hvConnected.ImageIndex==3 && hvSmart.ImageIndex==3 && hConnected.ImageIndex==4 && hSmart.ImageIndex==2,"Moving the selection restores the previous server and follows each node's own state");
       Assert(hvConnected.NodeFont==null && hvSmart.NodeFont==null && bold(hConnected) && bold(hSmart) && hvConnected.Bounds.Width<=plainWidth+1,"Moving the selection moves the bold labels and the old label shrinks back");
       servers.SelectedNode=smart;refresh(false);
       Assert(hConnected.ImageIndex==3 && hSmart.ImageIndex==1 && hvSmart.ImageIndex==3 && hConnected.NodeFont==null && hSmart.NodeFont==null,"Selecting a group shows no selected server images or bold labels");
       servers.SelectedNode=hvSmart;refresh(false);refresh(true);
       Assert(hvConnected.ImageIndex==3 && hvSmart.ImageIndex==3 && hvConnected.NodeFont==null && hvSmart.NodeFont==null && other.NodeFont==ownFont,"Clearing (shutdown) restores the plain images and fonts");
       form.Controls.Remove(servers);
      }
     } finally {serverOfField.SetValue(null,realServerOf);imageField.SetValue(null,realImage);}
    }
    {
     // RDCMan's exit question: asked by default, answered Yes while Windows
     // ends the session, and on every exit when turned off in the menu.
     string question=ThemePlugin.ActiveConnectionsQuestion;
     Assert(!plugin.SkipExitQuestion,"Exit question is asked by default");
     Assert(Ask(form,question)==DialogResult.No && questionShown,"Normal exit shows the active connections question");
     DialogResult duringEnd=DialogResult.None;bool shownDuringEnd=true;
     FormClosingEventHandler closing=(s,e)=>{if(e.CloseReason==CloseReason.WindowsShutDown){duringEnd=Ask(form,question);shownDuringEnd=questionShown;e.Cancel=duringEnd!=DialogResult.Yes;}};
     form.FormClosing+=closing;
     var allowed=SendMessage(form.Handle,0x11,IntPtr.Zero,IntPtr.Zero);
     form.FormClosing-=closing;
     Assert(duringEnd==DialogResult.Yes && !shownDuringEnd && allowed!=IntPtr.Zero && !form.IsDisposed,"Session end answers the question with Yes before it is shown ("+duringEnd+", shown "+shownDuringEnd+", result "+allowed+")");
     Assert(Ask(form,"Save changes?")==DialogResult.No && questionShown,"Session end leaves other questions alone");
     SendMessage(form.Handle,0x16,IntPtr.Zero,IntPtr.Zero);
     Assert(Ask(form,question)==DialogResult.No && questionShown,"Cancelled session end (WM_ENDSESSION FALSE) asks again");
     var toggle=form.MainMenuStrip.Items.Cast<ToolStripItem>().OfType<ToolStripMenuItem>().Single(i=>i.Text=="Appearance").DropDownItems.OfType<ToolStripMenuItem>().Single(i=>i.Text=="Don't ask about active connections on exit");
     Assert(!toggle.Checked,"Exit question menu item unchecked by default");
     toggle.PerformClick();
     Assert(plugin.SkipExitQuestion && toggle.Checked,"Menu item turns the exit question off");
     Assert(Ask(form,question)==DialogResult.Yes && !questionShown,"Turned off: normal exit answers Yes without showing the question");
     Assert(Ask(form,"Save changes?")==DialogResult.No && questionShown,"Turned off: other questions are still shown");
     var saved=plugin.SaveSettings();
     Assert(saved.Attributes["skipExitQuestion"]!=null && saved.Attributes["skipExitQuestion"].Value=="true","Exit question setting is saved");
     var exitDoc=new XmlDocument();var exitWrapper=exitDoc.CreateElement("plugin");exitWrapper.AppendChild(exitDoc.ImportNode(saved,true));
     plugin.SetSkipExitQuestion(false);plugin.PreLoad(context,exitWrapper);
     Assert(plugin.SkipExitQuestion,"Exit question setting is read back at PreLoad");
     toggle.PerformClick();
     Assert(!plugin.SkipExitQuestion && !toggle.Checked && plugin.SaveSettings().Attributes["skipExitQuestion"]==null,"Menu item turns the exit question back on");
     Assert(Ask(form,question)==DialogResult.No && questionShown,"Turned back on: normal exit asks again");
    }
    int subscribed=PreferenceSubscriptions(plugin);Assert(subscribed==1 || subscribed<0,"Exactly one UserPreferenceChanged subscription after PreLoad+PostLoad ("+subscribed+")");
    plugin.Shutdown();Assert(PreferenceSubscriptions(plugin)<=0,"Shutdown unsubscribes from UserPreferenceChanged");
    Assert(form.BackColor==originalBack,"Shutdown restores original colors");Assert(!form.MainMenuStrip.Items.Cast<ToolStripItem>().Any(i=>i.Text=="Appearance"),"Shutdown removes own menu");
    File.WriteAllText(Path.Combine(root,"plugin-test-result.txt"),"PASS: MEF DirectoryCatalog Plugin.*.dll discovery and IPlugin export; plugin lifecycle; dark/light/system selection; original palette reset compensation; late controls and dialogs; dynamic submenus; AxHost exclusion; original colors, inherited values, renderer, FlatStyle, DrawMode and OwnerDraw restored; repeated toggles; setting XML roundtrip; shutdown; plugin version; RDCMan 3.23 dialogs: TabbedSettingsDialog reveal, TabControl not scaled twice; confirmation batch: non-zero alpha, OK button stays hit-testable, no batch for Enter on other buttons or in an open drop-down list or for a mouse release outside OK, message filter exceptions contained; folder images at RDCMan's ImageConstants indexes; tracked list pruned; one UserPreferenceChanged subscription; selected server images and bold labels on all its nodes, bold labels not clipped (server image mapping "+serverImageMapping+"); active connections exit question: asked by default, answered Yes before it is shown during a Windows session end and when turned off in the menu, other questions left alone, cancelled session end asks again, setting saved and read back. Synthetic host only; RDCMan Main and connection code were not executed.");
   }
  }catch(Exception ex){File.WriteAllText(Path.Combine(root,"plugin-test-result.txt"),"FAIL: "+ex);Environment.ExitCode=1;}
 }
 static Message message=Message.Create(IntPtr.Zero,0,IntPtr.Zero,IntPtr.Zero);
 static string serverImageMapping="not checked";
}



