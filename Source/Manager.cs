using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using J=System.Collections.Generic.Dictionary<string,object>;

class Manager:Form {
 static string game,file;
 const string ManagerVersion="0.4.0",ReleaseRepo="Ketzui/MW5-Mod-Manager";
 static string WorkshopRoot{get{return Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(game)),@"workshop\content\784080");}}
 static string ModListPath(string root){return Path.Combine(root,@"MW5Mercs\Mods\modlist.json");}
 static bool ValidGame(string root){
  try{return !String.IsNullOrWhiteSpace(root)&&File.Exists(Path.Combine(root,"MechWarrior.exe"))&&File.Exists(ModListPath(root))&&Directory.Exists(Path.Combine(root,@"MW5Mercs\Content"));}
  catch{return false;}
 }
 static string CleanPath(string p){return Path.GetFullPath(p.Trim()).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);}
 static string VdfUnescape(string p){return p.Replace("\\\\","\\").Replace("\\\"","\"");}
 static List<string> LibraryPaths(string steam){
  var paths=new List<string>{steam};
  string vdf=Path.Combine(steam,@"steamapps\libraryfolders.vdf");
  if(File.Exists(vdf)){
   string raw=File.ReadAllText(vdf);
   foreach(System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(raw,@"(?im)^\s*""(?:path|\d+)""\s+""((?:\\.|[^""\\])*)""\s*$")){
    string path=VdfUnescape(m.Groups[1].Value);if(Path.IsPathRooted(path))paths.Add(path);
   }
  }
  return paths.Select(CleanPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
 }
 static List<string> FindGames(IEnumerable<string> roots){
  var result=new List<string>();
  foreach(string steam in roots.Where(x=>!String.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase)){
   List<string> libs;try{libs=LibraryPaths(steam);}catch{continue;}
   foreach(string lib in libs)try{
    string apps=Path.Combine(lib,"steamapps"),manifest=Path.Combine(apps,"appmanifest_784080.acf");
    if(!File.Exists(manifest))continue;
    string raw=File.ReadAllText(manifest);
    var id=System.Text.RegularExpressions.Regex.Match(raw,@"(?im)^\s*""appid""\s+""(\d+)""");
    var dir=System.Text.RegularExpressions.Regex.Match(raw,@"(?im)^\s*""installdir""\s+""((?:\\.|[^""\\])*)""");
    if(!id.Success||id.Groups[1].Value!="784080"||!dir.Success)continue;
    string name=VdfUnescape(dir.Groups[1].Value);if(String.IsNullOrWhiteSpace(name)||name!=Path.GetFileName(name)||name=="."||name=="..")continue;
    string candidate=CleanPath(Path.Combine(apps,"common",name));
    if(ValidGame(candidate))result.Add(candidate);
   }catch{}
  }
  return result.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
 }
 static IEnumerable<string> SteamRoots(){
  var roots=new List<string>();
  foreach(var hive in new[]{Microsoft.Win32.RegistryHive.CurrentUser,Microsoft.Win32.RegistryHive.LocalMachine})
   foreach(var view in new[]{Microsoft.Win32.RegistryView.Registry32,Microsoft.Win32.RegistryView.Registry64})try{
    using(var h=Microsoft.Win32.RegistryKey.OpenBaseKey(hive,view))
    using(var k=h.OpenSubKey(@"SOFTWARE\Valve\Steam"))if(k!=null){
     foreach(string key in new[]{"SteamPath","InstallPath"}){var value=k.GetValue(key) as string;if(!String.IsNullOrWhiteSpace(value))roots.Add(value);}
    }
   }catch{}
  foreach(var p in Process.GetProcessesByName("steam"))try{roots.Add(Path.GetDirectoryName(p.MainModule.FileName));}catch{}finally{p.Dispose();}
  roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam"));
  roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Steam"));
  return roots;
 }
 static string LocationFile{get{return Path.Combine(data,"GameLocation.txt");}}
 static string SelectGame(string start){
  using(var dialog=new FolderBrowserDialog{Description="Select the MW5 game folder containing MechWarrior.exe and MW5Mercs. If no modlist exists, launch MW5 once first.",ShowNewFolderButton=false}){
   if(!String.IsNullOrWhiteSpace(start)&&Directory.Exists(start))dialog.SelectedPath=start;
   if(dialog.ShowDialog()!=DialogResult.OK)return null;
   string path=CleanPath(dialog.SelectedPath);if(!ValidGame(path))throw new Exception("That folder is not an initialized MW5 installation. Choose the folder containing MechWarrior.exe and MW5Mercs\\Mods\\modlist.json.");
   return path;
  }
 }
 static void SetGame(string root){game=CleanPath(root);file=ModListPath(game);}
 static bool ResolveGame(bool remember){
  if(File.Exists(LocationFile))try{string saved=File.ReadAllText(LocationFile).Trim();if(ValidGame(saved)){SetGame(saved);return true;}}catch{}
  var found=FindGames(SteamRoots());
  string selected=found.Count==1?found[0]:SelectGame(found.FirstOrDefault());
  if(selected==null)return false;
  SetGame(selected);if(remember)Write(LocationFile,game);return true;
 }
 static readonly string[] SplashNames={"piranha-logo-sound.bk2","piranha-logo-nosound.bk2","legalsplash-pc.bk2"};
 enum SplashState{Enabled,Disabled,Mixed,Unavailable}
 static string MoviesPath{get{return Path.Combine(game,@"MW5Mercs\Content\Movies");}}
 static SplashState ReadSplash(string dir){
  int backed=0;foreach(string name in SplashNames){
   string f=Path.Combine(dir,name),bak=f+".bak";bool a=File.Exists(f),b=File.Exists(bak);
   if(a==b||Directory.Exists(f)||Directory.Exists(bak))return SplashState.Unavailable;
   if(b)backed++;
  }
  return backed==0?SplashState.Enabled:backed==SplashNames.Length?SplashState.Disabled:SplashState.Mixed;
 }
 static void SetSplash(string dir,bool skip){
  if(ReadSplash(dir)==SplashState.Unavailable)throw new IOException("One or more startup videos are missing or both copies exist. No files changed. Restore or resolve the duplicate files first.");
  var done=new List<KeyValuePair<string,string>>();
  try{
   foreach(string name in SplashNames){
    string f=Path.Combine(dir,name),bak=f+".bak";
    string from=skip?f:bak,to=skip?bak:f;
    if(File.Exists(from)){if(File.Exists(to))throw new IOException("Destination already exists: "+to);File.Move(from,to);done.Add(new KeyValuePair<string,string>(from,to));}
    else if(!File.Exists(to))throw new IOException("Startup video missing: "+name);
   }
   if(ReadSplash(dir)!=(skip?SplashState.Disabled:SplashState.Enabled))throw new IOException("Startup video verification failed.");
  }catch(Exception e){
   var errors=new List<string>();foreach(var move in done.AsEnumerable().Reverse())try{File.Move(move.Value,move.Key);}catch(Exception undo){errors.Add(undo.Message);}
   if(errors.Count>0)throw new IOException("Startup video change failed; rollback incomplete. Check the Movies folder. "+String.Join("; ",errors),e);
   throw new IOException("Startup video change failed; completed renames were rolled back. "+e.Message,e);
  }
 }
 static string data=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Settings");
 static string crashes=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@"AppData\Local\MW5Mercs\Saved\Crashes");
 static JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=33554432};
 static J Read(string path){return json.Deserialize<J>(File.ReadAllText(path));}
 static J Mods(J x){return (J)x["modStatus"];}
 static string Str(J x,string k){return x.ContainsKey(k)?Convert.ToString(x[k]):"";}
 static Color bg=Color.FromArgb(20,28,37),panel=Color.FromArgb(35,47,60),mint=Color.FromArgb(102,226,193),pale=Color.FromArgb(193,207,222);
 static bool test=false;
 static void Write(string path,string value){
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllText(tmp,value,new UTF8Encoding(false));
   if(File.ReadAllText(tmp)!=value)throw new IOException("Verification failed.");
   if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static string Link(){
  string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"MW5 Mod Manager.lnk");
  if(!File.Exists(path)){
   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   dynamic sc=shell.CreateShortcut(path);
   sc.TargetPath=Application.ExecutablePath;
   sc.WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory;
   sc.Description="Manage MechWarrior 5 mods and launch through Steam";
   sc.IconLocation=game+@"\MechWarrior.exe,0"; sc.Save();
  }
  if(!File.Exists(path))throw new IOException("Shortcut was not created.");
  return path;
 }
 class Budget{public int remaining=16*1024*1024,reads=20000;public Action<byte[]> inspect;}
 class Parts{
  public Dictionary<string,string> digests=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  public void Add(string ext,string value){
   if(digests.ContainsKey(ext)&&digests[ext]!=value)value=null;
   digests[ext]=value;
  }
 }
 class Mod{
  string[] pakFiles;
  public HashSet<string> Names(string path){
   if(!pakOK)return null;
   var words=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   var budget=new Budget{remaining=2*1024*1024};
   budget.inspect=payload=>{
    foreach(System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(Encoding.ASCII.GetString(payload),@"[A-Za-z_][A-Za-z_0-9/]{4,}")){
     string word=match.Value;
     if(word.Length<=96&&!System.Text.RegularExpressions.Regex.IsMatch(word,@"[A-F0-9]{12}|^K2Node|^CallFunc|^Temp_|^Default__|^ExecuteUbergraph|/"))words.Add(word);
    }
   };
   var part=new Parts();
   var wanted=new Dictionary<string,Parts>(StringComparer.OrdinalIgnoreCase){{path,part}};
   try{foreach(var fileName in pakFiles)DirectoryIndex(fileName,null,wanted,budget);}
   catch(IOException){return null;}catch(InvalidDataException){return null;}catch(UnauthorizedAccessException){return null;}catch(ArgumentException){return null;}
   return part.digests.Count==1&&part.digests.Values.First()!=null&&words.Count>0?words:null;
  }
  public Dictionary<string,Parts> content=new Dictionary<string,Parts>(StringComparer.OrdinalIgnoreCase);
  public void CompareFiles(IEnumerable<string> keys,Budget budget){
   if(!pakOK)return;
   var wanted=new Dictionary<string,Parts>(StringComparer.OrdinalIgnoreCase);
   foreach(string key in keys){
    var parts=new Parts();content[key]=parts;wanted[key]=parts;
    string stem=Path.ChangeExtension(key,null);
    foreach(string ext in new[]{".uexp",".ubulk",".uptnl",".m.ubulk",".o.ubulk",".ufont"})wanted[stem+ext]=parts;
   }
   try{foreach(var fileName in pakFiles)DirectoryIndex(fileName,null,wanted,budget);}
   catch(IOException){Drop(keys);}catch(InvalidDataException){Drop(keys);}catch(UnauthorizedAccessException){Drop(keys);}catch(ArgumentException){Drop(keys);}
  }
  void Drop(IEnumerable<string> keys){foreach(string key in keys)content.Remove(key);}
  public static string Digest(BinaryReader r,byte[] encoded,int loc,long end,Budget budget){
   if(loc<0||loc>encoded.Length-12||budget.reads--<=0)return null;
   uint flags=BitConverter.ToUInt32(encoded,loc);
   if((flags&0x1fffffffU)!=0)return null;
   bool shortPos=(flags&0x80000000U)!=0,shortSize=(flags&0x40000000U)!=0;
   long addr=shortPos?BitConverter.ToUInt32(encoded,loc+4):BitConverter.ToInt64(encoded,loc+4);
   int sizePos=loc+(shortPos?8:12);
   if(sizePos>encoded.Length-(shortSize?4:8))return null;
   long length=shortSize?BitConverter.ToUInt32(encoded,sizePos):BitConverter.ToInt64(encoded,sizePos);
   if(addr<0||length<0||addr>end-53-length)return null;
   r.BaseStream.Position=addr;r.ReadInt64();
   if(r.ReadInt64()!=length||r.ReadInt64()!=length||r.ReadInt32()!=0)return null;
   byte[] expected=r.ReadBytes(20);
   if(r.ReadByte()!=0)return null;r.ReadInt32();
   if(expected.Length!=20||expected.All(v=>v==0))return null;if(length>budget.remaining||budget.reads<19900)return BitConverter.ToString(expected);budget.remaining-=(int)length;
   byte[] payload=r.ReadBytes((int)length);
   if(payload.Length!=length)return null;
   using(var check=System.Security.Cryptography.SHA1.Create())
    if(!check.ComputeHash(payload).SequenceEqual(expected))return null;
   if(budget.inspect!=null)budget.inspect(payload);
   return BitConverter.ToString(expected);
  }
  public bool pakOK;
  static string PakString(BinaryReader b){
   int n=b.ReadInt32();if(n<-8192||n>8192)throw new InvalidDataException();
   return (n<0?Encoding.Unicode:Encoding.UTF8).GetString(b.ReadBytes(n<0?-2*n:n)).TrimEnd('\0');
  }
  static void DirectoryIndex(string file,HashSet<string> found,Dictionary<string,Parts> wanted=null,Budget budget=null){
   using(var r=new BinaryReader(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))){
    var f=r.BaseStream;f.Seek(-205,SeekOrigin.End);
    if(r.ReadByte()!=0||r.ReadUInt32()!=0x5A6F12E1||r.ReadInt32()!=11)throw new InvalidDataException();
    long offset=r.ReadInt64();if(offset<0||offset>=f.Length)throw new InvalidDataException();f.Position=offset;
    string root=PakString(r);int total=r.ReadInt32();r.ReadInt64();if(r.ReadInt32()!=0)r.ReadBytes(36);
    if(r.ReadInt32()==0)throw new InvalidDataException();
    long pos=r.ReadInt64(),len=r.ReadInt64();
    if(pos<0||len<4||len>64000000||pos>f.Length-len||total<0||total>500000)throw new InvalidDataException();
    byte[] encoded=null;
    if(wanted!=null){
     r.ReadBytes(20);int lenEntries=r.ReadInt32();
     if(lenEntries<0||lenEntries>32000000||lenEntries>f.Length-f.Position)throw new InvalidDataException();
     encoded=r.ReadBytes(lenEntries);
    }
    f.Position=pos;
    using(var b=new BinaryReader(new MemoryStream(r.ReadBytes((int)len)))){
     int dirs=b.ReadInt32(),read=0;if(dirs<0||dirs>500000)throw new InvalidDataException();
     for(int i=0;i<dirs;i++){
      string dir=PakString(b);int count=b.ReadInt32();if(count<0||count>total-read)throw new InvalidDataException();
      for(int j=0;j<count;j++){
       string name=PakString(b);int loc=b.ReadInt32();read++;
       if(wanted==null&&!name.EndsWith(".uasset",StringComparison.OrdinalIgnoreCase)&&!name.EndsWith(".umap",StringComparison.OrdinalIgnoreCase))continue;
       string path=(root+dir+name).Replace('\\','/').Replace("//","/");
       const string content="../../../MW5Mercs/Content/";
       if(path.StartsWith(content,StringComparison.OrdinalIgnoreCase))path="/Game/"+path.Substring(content.Length);
       else path="/PAK/"+path.TrimStart('.','/');
       if(wanted==null)found.Add(path);
       else{
        Parts parts;
        if(wanted.TryGetValue(path,out parts)){
         string ext=path.EndsWith(".m.ubulk",StringComparison.OrdinalIgnoreCase)?".m.ubulk":path.EndsWith(".o.ubulk",StringComparison.OrdinalIgnoreCase)?".o.ubulk":Path.GetExtension(path).ToLowerInvariant();
         parts.Add(ext,Digest(r,encoded,loc,offset,budget));
        }
       }
      }
     }
     if(read!=total)throw new InvalidDataException();
    }
   }
  }
  void ScanPaks(string[] paths){
   var found=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   try{
    foreach(string path in paths)DirectoryIndex(path,found);
    if(found.Count==0)return;
    assets=found;gap=null;pakOK=true;pakFiles=paths;
   }catch(IOException){}catch(InvalidDataException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
  }
  public HashSet<string> assets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  public string gap="Manifest unavailable";
  public int shared;
  public Color light=Color.White;
  public void Manifest(object value){
   assets.Clear();gap="No asset list";
   var entries=value as System.Collections.IEnumerable;
   if(entries==null||value is string)return;
   int invalid=0;
   foreach(object item in entries){
    string path=(item as string??"").Trim().Replace('\\','/').TrimStart('/');
    while(path.Contains("//"))path=path.Replace("//","/");
    if(path.Length==0){invalid++;continue;}
    assets.Add("/"+path);
   }
   gap=invalid>0?"Incomplete asset list":assets.Count==0?"Empty asset list":null;
  }
  public string id,name,ver,state,info;
  public bool on,orig,remove,discovered;
  public ListViewItem row;
  public decimal? order,originalOrder,authorOrder;
  public string orderSource;
  void ReadOrder(J fields,string source){
   foreach(string field in new[]{"loadOrder","defaultLoadOrder"}){
    decimal n;
    if(fields.ContainsKey(field)&&decimal.TryParse(Convert.ToString(fields[field],System.Globalization.CultureInfo.InvariantCulture),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out n)){
     order=n; orderSource=source+" / "+field; return;
    }
   }
  }
  public Mod(string key,J x){
   id=key; on=orig=(bool)x["bEnabled"];
   var paths=((System.Collections.IEnumerable)x["cachedPakPaths"]).Cast<object>().Select(v=>Convert.ToString(v)).ToArray();
   string folder=Path.Combine(Path.GetDirectoryName(file),key);
   if(key.All(char.IsDigit))folder=Path.Combine(WorkshopRoot,key);
   string meta=Path.Combine(folder,"mod.json");
   name=paths.Length>0?Path.GetFileNameWithoutExtension(paths[0]):key;
   if(File.Exists(meta))try{J j=Read(meta);ReadOrder(j,"mod.json");if(Str(j,"displayName").Length>0)name=Str(j,"displayName");ver=Str(j,"version");info=Str(j,"description");if(j.ContainsKey("manifest"))Manifest(j["manifest"]);}catch{gap="Unreadable manifest";}
   authorOrder=order;ReadOrder(x,"modlist.json");originalOrder=order;
   state=paths.Length>0 && paths.All(p=>Path.IsPathRooted(p)&&File.Exists(p))?"Installed":
    (key.All(char.IsDigit)&&!Directory.Exists(folder)&&paths.Length>0&&paths.All(p=>Path.IsPathRooted(p)&&!File.Exists(p))?"Missing":"Check paths");
   if(state=="Installed")ScanPaks(paths);
   info=(order.HasValue?"Load order "+order+" from "+orderSource:"Load order unavailable")+"\r\n"+(pakOK?"PAK index":"Manifest")+" / "+assets.Count+" assets\r\n"+(info??"")+"\r\n"+String.Join("\r\n",paths);
  }
 }
 List<Mod> mods=new List<Mod>();
 int discoveryGaps;
 string original;
 bool busy=false, dirty=false;
 class ModList:ListView{
  public Action<Mod,int> Adjust;
  public Action<Mod> OpenOverlaps;
  static Rectangle Lamp(Rectangle r){
   int size=Math.Min(16,Math.Max(9,r.Height-10));
   return new Rectangle(r.Right-12-size,r.Top+(r.Height-size)/2,size,size);
  }
  public Mod LightAt(Point p){
   if(p.X<0||p.Y<0)return null;
   var h=HitTest(p);
   if(h.Item==null||h.SubItem!=h.Item.SubItems[5])return null;
   var box=Lamp(h.SubItem.Bounds);box.Inflate(5,4);
   return box.Contains(p)?h.Item.Tag as Mod:null;
  }
  public ModList(){DoubleBuffered=true;OwnerDraw=true;DrawColumnHeader+=(s,e)=>e.DrawDefault=true;DrawSubItem+=DrawCell;}
  static Rectangle Zone(Rectangle r,int d){
   int w=Math.Min(r.Width/3,Math.Max(22,r.Height+4));
   return new Rectangle(d<0?r.Left+2:r.Right-w-2,r.Top+1,Math.Max(0,w),Math.Max(0,r.Height-2));
  }
  static bool CanEdit(Mod m){return m!=null&&m.order.HasValue&&!m.remove&&m.state=="Installed";}
  static readonly Color selectedRow=Color.FromArgb(21,94,148),okColor=Color.FromArgb(78,223,151);
  public static string StatusSymbol(Mod m){
   if(m==null||!m.on||m.remove)return "-";
   if(m.light==Color.FromArgb(255,85,88))return "conflict";
   if(m.light==Color.FromArgb(60,222,142)||(m.shared==0&&m.state=="Installed"&&m.pakOK&&m.gap==null&&m.assets.Count>0))return "check";
   return "?";
  }
  public static Color RowBackground(bool selected){return selected?selectedRow:panel;}
  void DrawCell(object sender,DrawListViewSubItemEventArgs e){
   var m=e.Item.Tag as Mod;var r=e.Bounds;
   if(m==null){e.DrawDefault=true;return;}
   var back=RowBackground(e.Item.Selected);
   using(var brush=new SolidBrush(back))e.Graphics.FillRectangle(brush,r);
   var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
   Color fore=e.Item.Selected?Color.White:e.SubItem.ForeColor;
   if(e.ColumnIndex==5){
    var lamp=Lamp(r);string symbol=StatusSymbol(m);
    TextRenderer.DrawText(e.Graphics,e.SubItem.Text,Font,new Rectangle(r.Left,r.Top,Math.Max(0,lamp.Left-r.Left-2),r.Height),fore,flags);
    var old=e.Graphics.SmoothingMode;e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    if(symbol=="check"){
     using(var pen=new Pen(okColor,2.4f)){pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;pen.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;e.Graphics.DrawLines(pen,new[]{new PointF(lamp.Left+1,lamp.Top+lamp.Height*.52f),new PointF(lamp.Left+lamp.Width*.40f,lamp.Bottom-2),new PointF(lamp.Right-1,lamp.Top+1)});}
    }else if(symbol=="conflict"){using(var brush=new SolidBrush(m.light))e.Graphics.FillEllipse(brush,lamp);}
    else TextRenderer.DrawText(e.Graphics,symbol,Font,lamp,symbol=="?"?Color.Gold:Color.FromArgb(174,190,205),flags);
    e.Graphics.SmoothingMode=old;return;
   }
   if(e.ColumnIndex==1){
    TextRenderer.DrawText(e.Graphics,e.SubItem.Text,Font,r,fore,flags);
    if(!CanEdit(m))return;
    foreach(int d in new[]{-1,1}){
     Rectangle z=Zone(r,d);
     using(var brush=new SolidBrush(e.Item.Selected?Color.FromArgb(35,111,166):Color.FromArgb(58,78,96)))e.Graphics.FillRectangle(brush,z);
     TextRenderer.DrawText(e.Graphics,d<0?"\u2212":"+",Font,z,e.Item.Selected?Color.White:mint,flags);
    }
    return;
   }
   int left=r.Left+5;
   if(e.ColumnIndex==0){
    var state=e.Item.Checked?System.Windows.Forms.VisualStyles.CheckBoxState.CheckedNormal:System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedNormal;
    Size sz=CheckBoxRenderer.GetGlyphSize(e.Graphics,state);
    var point=new Point(r.Left+3,r.Top+(r.Height-sz.Height)/2);
    CheckBoxRenderer.DrawCheckBox(e.Graphics,point,state);left=point.X+sz.Width+4;
   }
   TextRenderer.DrawText(e.Graphics,e.SubItem.Text,Font,new Rectangle(left,r.Top,Math.Max(0,r.Right-left-4),r.Height),fore,(flags&~TextFormatFlags.HorizontalCenter)|TextFormatFlags.Left);
  }
  public int Direction(Point p,out Mod mod){
   mod=null;if(p.X<0||p.Y<0)return 0;
   var h=HitTest(p);if(h.Item==null||h.SubItem!=h.Item.SubItems[1])return 0;
   mod=(Mod)h.Item.Tag;if(!CanEdit(mod))return 0;
   Rectangle r=h.SubItem.Bounds;
   return Zone(r,-1).Contains(p)?-1:Zone(r,1).Contains(p)?1:0;
  }
  protected override void WndProc(ref Message msg){
   if(msg.Msg==0x201||msg.Msg==0x203){
    var point=new Point(unchecked((int)msg.LParam.ToInt64()));
    var lamp=LightAt(point);
    if(lamp!=null){if(msg.Msg==0x201&&OpenOverlaps!=null)OpenOverlaps(lamp);return;}
    Mod m;int d=Direction(point,out m);
    if(d!=0){if(msg.Msg==0x201&&Adjust!=null)Adjust(m,d);return;}
   }
   base.WndProc(ref msg);
  }
 }
 ModList list=new ModList();
 ToolTip hover=new ToolTip{InitialDelay=220,ReshowDelay=70,AutoPopDelay=20000,ShowAlways=true,OwnerDraw=true};
 System.Windows.Forms.Timer hoverDelay=new System.Windows.Forms.Timer{Interval=280};
 string tip="";
 List<Hit> currentHits=new List<Hit>();
 string OverlapTip(Mod m){
  if(!m.on||m.remove)return "Disabled. Right-click to preview potential overlaps.";
  if(m.state!="Installed")return "Check this mod's files before comparing assets.";
  var hits=currentHits.Where(h=>h.owners.Contains(m)).ToList();
  string text=hits.Count==0?(m.assets.Count==0?"No readable asset list.":m.pakOK?"No shared paths found in the scanned assets.":"No shared paths found in available metadata; PAK scan incomplete."):
    String.Join("\r\n\r\n",hits.Take(5).Select(h=>h.comparison+"   /   "+h.Level+"   /   "+Path.GetFileName(h.path)+"\r\nWith "+String.Join(", ",h.owners.Where(x=>x!=m).Select(x=>x.name+" ("+x.order+")"))+"\r\n"+h.evidence+"\r\nLikely precedence: "+h.Result));
  if(hits.Count>5)text+="\r\n+"+(hits.Count-5)+" more. Right-click for all paths.";
  return text+(m.gap==null?"":"\r\n"+m.gap)+"\r\nClick the status symbol for details.";
 }
 const TextFormatFlags TipFlags=TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
 class TipLayout {public string text;public Size size;public bool clipped;}
 static TipLayout LayoutTip(string text,Font font,Rectangle screen){
  int pad=12,width=Math.Min(560,Math.Max(90,screen.Width-32)),maxH=Math.Min(520,Math.Max(64,screen.Height-32));
  maxH=Math.Min(maxH,Math.Max(64,(int)(screen.Height*.70)));
  int content=Math.Max(1,width-pad*2),height=Math.Max(1,maxH-pad*2);
  Func<string,Size> measure=v=>TextRenderer.MeasureText(v,font,new Size(content,Int32.MaxValue),TipFlags);
  string value=text??"";string suffix="\r\n\r\n... Right-click > Mod details for the full text.";
  bool clipped=value.Length>16000;
  if(clipped)value=value.Substring(0,16000);
  if(clipped||measure(value).Height>height){
   clipped=true;int lo=0,hi=value.Length;
   while(lo<hi){int mid=(lo+hi+1)/2;if(measure(value.Substring(0,mid)+suffix).Height<=height)lo=mid;else hi=mid-1;}
   value=value.Substring(0,lo).TrimEnd()+suffix;
  }
  var m=measure(value);
  return new TipLayout{text=value,clipped=clipped,size=new Size((clipped||m.Height>font.Height*1.5?width:Math.Min(width,Math.Max(50,m.Width+pad*2))),Math.Min(maxH,Math.Max(30,m.Height+pad*2)))};
 }
 static Point TipPosition(Point mouse,Rectangle screen,Size size){
  int x=Math.Max(screen.Left,Math.Min(mouse.X+12,screen.Right-size.Width));
  int y=mouse.Y+22;
  if(y+size.Height>screen.Bottom)y=mouse.Y-size.Height-12;
  y=Math.Max(screen.Top,Math.Min(y,screen.Bottom-size.Height));
  return new Point(x,y);
 }
 TipLayout activeTip;
 void ConfigureHover(){
  hover.Popup+=(s,e)=>{
   string text=e.AssociatedControl==list?tip:e.AssociatedControl==null?"":hover.GetToolTip(e.AssociatedControl);
   var area=Screen.FromPoint(Cursor.Position).WorkingArea;
   activeTip=LayoutTip(text,Font,area);e.ToolTipSize=activeTip.size;
  };
  hover.Draw+=(s,e)=>{
   var layout=activeTip??LayoutTip(e.ToolTipText,Font,Screen.FromPoint(Cursor.Position).WorkingArea);
   using(var brush=new SolidBrush(bg))e.Graphics.FillRectangle(brush,e.Bounds);
   using(var pen=new Pen(Color.FromArgb(71,99,117)))e.Graphics.DrawRectangle(pen,e.Bounds.Left,e.Bounds.Top,e.Bounds.Width-1,e.Bounds.Height-1);
   var bounds=Rectangle.Inflate(e.Bounds,-12,-12);
   TextRenderer.DrawText(e.Graphics,layout.text,Font,bounds,pale,TipFlags);
  };
 }
 void ShowModDetails(Mod m){
  if(m==null)return;
  using(var form=new Form{Text="MW5 / "+m.name,StartPosition=FormStartPosition.CenterParent,Size=new Size(760,560),MinimumSize=new Size(420,300),BackColor=bg,ForeColor=pale,Font=Font}){
   var display=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,WordWrap=true,ScrollBars=ScrollBars.Vertical,BackColor=panel,ForeColor=pale,Font=Font,Text=m.info,BorderStyle=BorderStyle.None};
   form.Controls.Add(display);display.Select(0,0);form.ShowDialog(this);
  }
 }
 void SetTip(string value){
  if(tip==value)return;
  hoverDelay.Stop();if(list.IsHandleCreated)hover.Hide(list);
  tip=value;if(tip.Length>0)hoverDelay.Start();
 }
 void HoverCell(object sender,MouseEventArgs e){
  var h=list.HitTest(e.Location);Mod m;
  int d=list.Direction(e.Location,out m);
  list.Cursor=d==0&&list.LightAt(e.Location)==null?Cursors.Default:Cursors.Hand;
  if(h.Item==null){SetTip("");return;}
  m=(Mod)h.Item.Tag;
  if(h.SubItem==h.Item.SubItems[5])SetTip(OverlapTip(m));
  else if(d!=0)SetTip(d<0?"Decrease priority by 1":"Increase priority by 1");
  else SetTip(h.Item.ToolTipText);
 }
 TextBox filter=new TextBox();
 ComboBox profiles=new ComboBox();
 Label status=new Label(),summary=new Label(),location=new Label();
 CheckBox splash=new CheckBox();
 Button updateButton; bool updateBusy=false; Version availableVersion; string updateInfo="Not checked yet.";
 class ReleaseResult{public Version latest;public string error;}
 static Version LatestVersion(string raw){
  var releases=json.DeserializeObject(raw) as System.Collections.IEnumerable;
  if(releases==null||releases is string||releases is J)throw new FormatException("Invalid GitHub release response.");
  Version newest=null;
  foreach(var item in releases){
   var entry=item as J;if(entry==null||!entry.ContainsKey("draft")||!(entry["draft"] is bool)||(bool)entry["draft"])continue;
   string tag=Str(entry,"tag_name");
   if(!System.Text.RegularExpressions.Regex.IsMatch(tag,@"^v?\d+\.\d+\.\d+$"))continue;
   Version value;if(Version.TryParse(tag.TrimStart('v'),out value)&&(newest==null||value>newest))newest=value;
  }
  return newest;
 }
 static ReleaseResult ReadRelease(){
  try{
   System.Net.ServicePointManager.SecurityProtocol|=System.Net.SecurityProtocolType.Tls12;
   var req=(System.Net.HttpWebRequest)System.Net.WebRequest.Create("https://api.github.com/repos/"+ReleaseRepo+"/releases?per_page=50");
   req.Method="GET";req.UserAgent="MW5-Mod-Manager/"+ManagerVersion;req.Accept="application/vnd.github+json";req.Timeout=12000;req.ReadWriteTimeout=12000;req.AllowAutoRedirect=false;req.UseDefaultCredentials=false;
   using(var res=(System.Net.HttpWebResponse)req.GetResponse())
   using(var stream=res.GetResponseStream())
   using(var buffer=new MemoryStream()){
    if(res.StatusCode!=System.Net.HttpStatusCode.OK)return new ReleaseResult{error="Release check unavailable."};
    byte[] bytes=new byte[8192];int n;
    while((n=stream.Read(bytes,0,bytes.Length))>0){
     if(buffer.Length+n>2*1024*1024)return new ReleaseResult{error="Release response exceeded the size limit."};
     buffer.Write(bytes,0,n);
    }
    var latest=LatestVersion(Encoding.UTF8.GetString(buffer.ToArray()));
    return latest==null?new ReleaseResult{error="No numbered releases were found."}:new ReleaseResult{latest=latest};
   }
  }catch(System.Net.WebException){return new ReleaseResult{error="GitHub release check unavailable (network or rate limit). Retry later."};}
   catch(Exception){return new ReleaseResult{error="Update check unavailable. Retry later or check the releases page."};}
 }
 void OpenReleases(){Process.Start(new ProcessStartInfo("https://github.com/"+ReleaseRepo+"/releases"){UseShellExecute=true});}
 void CheckUpdates(bool manual){
  if(updateBusy)return;
  if(manual&&availableVersion!=null){OpenReleases();return;}
  updateBusy=true;updateButton.Text="Checking...";
  hover.SetToolTip(updateButton,"Checking GitHub release versions...");
  System.Threading.Tasks.Task.Factory.StartNew(()=>ReadRelease()).ContinueWith(task=>{
   if(IsDisposed||!IsHandleCreated)return;
   try{BeginInvoke(new Action(()=>{
    if(IsDisposed)return;
    updateBusy=false;
    var answer=task.IsFaulted?new ReleaseResult{error="Update check unavailable."}:task.Result;
    availableVersion=answer.latest!=null&&answer.latest>new Version(ManagerVersion)?answer.latest:null;
    updateInfo=answer.error??(availableVersion!=null?"New release v"+availableVersion+" available. Click to open the release downloads.":"Manager v"+ManagerVersion+" is up to date.");
    updateButton.Text=availableVersion!=null?"Update available":"Check updates";
    updateButton.BackColor=availableVersion!=null?mint:panel;updateButton.ForeColor=availableVersion!=null?bg:Color.White;
    hover.SetToolTip(updateButton,updateInfo);
    if(manual&&availableVersion!=null){if(Ask(updateInfo+"\r\n\r\nOpen the release page?"))OpenReleases();}
    else if(manual&&answer.error!=null){
     if(Ask(updateInfo+"\r\n\r\nOpen the public release page in your browser instead?"))OpenReleases();
    }else if(manual)MessageBox.Show(this,updateInfo,"MW5 Mod Manager",MessageBoxButtons.OK,MessageBoxIcon.Information);
   }));}catch(InvalidOperationException){}
  });
 }
 Button Btn(string title,int left,int top,int width,Action action,bool primary=false){
  Button b=new Button{Text=title,Left=left,Top=top,Width=width,Height=36,FlatStyle=FlatStyle.Flat,BackColor=primary?mint:panel,ForeColor=primary?bg:Color.White,Cursor=Cursors.Hand};
  b.FlatAppearance.BorderSize=0;
  b.Click+=(s,e)=>Guard(action);Controls.Add(b);return b;
 }
 void Guard(Action a){try{a();}catch(Exception e){MessageBox.Show(this,e.Message,"MW5 Mod Manager",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
 bool Ask(string q){return MessageBox.Show(this,q,"MW5 Mod Manager",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes;}
 Label L(string title,int x,int y,int w,int h,Color color,float size){
  var l=new Label{Text=title,Left=x,Top=y,Width=w,Height=h,ForeColor=color,Font=new Font("Segoe UI",size,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft};
  Controls.Add(l);return l;
 }
 const AnchorStyles bottom=AnchorStyles.Bottom|AnchorStyles.Left;
 public Manager(){
  Text="MW5 Mod Manager"; BackColor=bg; ForeColor=Color.White; Font=new Font("Segoe UI",10); AutoScaleMode=AutoScaleMode.Dpi; ConfigureHover();
  StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(966,720);MinimumSize=new Size(982,580);
  if(File.Exists(game+@"\MechWarrior.exe"))Icon=Icon.ExtractAssociatedIcon(game+@"\MechWarrior.exe");
  L("MW5   /   MOD MANAGER",20,10,410,44,mint,18);
  summary=L("",438,12,502,42,pale,10);
  list.OpenOverlaps=m=>Guard(()=>{SetTip("");ShowAssets(m);});
  L("Find",22,65,45,32,pale,10);
  filter.SetBounds(68,69,140,30); Controls.Add(filter);filter.TextChanged+=(s,e)=>Render();
  profiles.SetBounds(218,69,150,30);Controls.Add(profiles);
  Btn("Load profile",376,64,104,LoadProfile);
  Btn("Save profile",488,64,104,SaveProfile);
  Btn("Import",600,64,92,ImportProfile);
  Btn("Export",700,64,92,ExportProfile);
  Btn("Crash history",800,64,144,History);
  list.SetBounds(22,112,922,458); list.Anchor=bottom|AnchorStyles.Top|AnchorStyles.Right;
  list.View=View.Details;list.CheckBoxes=true;list.FullRowSelect=true;list.ShowItemToolTips=true;list.HideSelection=false;list.BackColor=panel;list.ForeColor=Color.White;list.BorderStyle=BorderStyle.None;
  list.Columns.Add("Enabled   /   Mod",309);list.Columns.Add("Load order \u2191",122,HorizontalAlignment.Center);list.Columns.Add("Version",84);list.Columns.Add("Files",124);list.Columns.Add("Workshop ID",141);list.Columns.Add("Overlaps",106,HorizontalAlignment.Center);Controls.Add(list);
  list.ColumnClick+=(s,e)=>{if(e.Column==1)ToggleOrder();};
  list.ItemChecked+=(s,e)=>{if(!busy && e.Item.Tag!=null){Mod m=(Mod)e.Item.Tag;if(m.on==e.Item.Checked)return;m.on=e.Item.Checked;UpdateStatus();if(list.IsHandleCreated)list.BeginInvoke(new Action(()=>{if(!IsDisposed&&mods.Contains(m)){Render();if(m.row.ListView==list){m.row.Focused=true;m.row.Selected=true;}}}));}};
  status=L("",22,577,920,35,pale,10);status.Anchor=bottom;
  splash.SetBounds(22,618,215,33);splash.Text="Skip startup videos";splash.ForeColor=mint;splash.ThreeState=true;splash.AutoCheck=false;splash.Anchor=bottom;Controls.Add(splash);
  splash.Click+=(s,e)=>Guard(()=>{try{ClosedGame();var current=ReadSplash(MoviesPath);if(current==SplashState.Unavailable)throw new IOException("Startup video state unavailable.");bool skip=current!=SplashState.Disabled;SetSplash(MoviesPath,skip);status.Text=skip?"Startup videos disabled. Takes effect next launch.":"Startup videos restored.";}finally{RefreshSplash();}});
  Btn("Game folder...",245,617,136,ChangeGame).Anchor=bottom;
  location=L("",394,617,385,36,pale,9);location.AutoEllipsis=true;location.Anchor=bottom|AnchorStyles.Right;
  updateButton=Btn("Check updates",790,617,154,()=>CheckUpdates(true));updateButton.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;hover.SetToolTip(updateButton,"Check public GitHub releases for manager v"+ManagerVersion+".");
  Activated+=(s,e)=>RefreshSplash();
  Btn("Reload",22,664,100,()=>{if(!dirty||Ask("Discard the unsaved changes and reload?"))RefreshFile();}).Anchor=bottom;
  Btn("Remove missing",132,664,162,Prune).Anchor=bottom;
  Btn("Mods folder",304,664,133,()=>Process.Start("explorer.exe","\""+Path.GetDirectoryName(file)+"\"")).Anchor=bottom;
  Btn("Manage DLC",447,664,150,()=>{
   Process.Start(new ProcessStartInfo("steam://gameproperties/784080/dlc"){UseShellExecute=true});
   status.Text="Requested MW5 Properties in Steam. Select DLC if the tab did not open automatically.";
  }).Anchor=bottom;
  list.ShowItemToolTips=false;list.MouseMove+=HoverCell;list.MouseLeave+=(s,e)=>SetTip("");
  hoverDelay.Tick+=(s,e)=>{
   hoverDelay.Stop();var pos=list.PointToClient(Cursor.Position);
   if(list.ClientRectangle.Contains(pos)&&tip.Length>0&&Form.ActiveForm==this){var area=Screen.FromPoint(Cursor.Position).WorkingArea;var layout=LayoutTip(tip,Font,area);var at=list.PointToClient(TipPosition(Cursor.Position,area,layout.size));hover.Show(tip,list,at.X,at.Y,20000);}
  };
  list.MouseDown+=(s,e)=>SetTip("");Deactivate+=(s,e)=>SetTip("");
  list.MouseWheel+=(s,e)=>SetTip("");Disposed+=(s,e)=>{hoverDelay.Dispose();hover.Dispose();};
  list.Adjust=(m,d)=>Guard(()=>{SetTip("");NudgeMod(m,d);});
  list.ColumnWidthChanging+=(s,e)=>{if(e.ColumnIndex==1&&e.NewWidth<116){e.NewWidth=116;e.Cancel=true;}};
  var menu=new ContextMenuStrip();
  menu.Items.Add("Mod details",null,(s,e)=>Guard(()=>{SetTip("");if(list.SelectedItems.Count==1)ShowModDetails((Mod)list.SelectedItems[0].Tag);}));
  menu.Items.Add("Show all overlaps",null,(s,e)=>Guard(()=>ShowAssets(null)));
  list.MultiSelect=false;
  menu.Items.Add("Show this mod's overlaps",null,(s,e)=>Guard(()=>{if(list.SelectedItems.Count==1)ShowAssets((Mod)list.SelectedItems[0].Tag);else ShowAssets(null);}));
  menu.Items.Add(new ToolStripSeparator());
  menu.Items.Add("Selected mod: -1 (earlier)",null,(s,e)=>Guard(()=>Nudge(-1)));
  menu.Items.Add("Selected mod: +1 (later)",null,(s,e)=>Guard(()=>Nudge(1)));
  menu.Items.Add(new ToolStripSeparator());
  menu.Items.Add("Assign unique priorities",null,(s,e)=>Guard(()=>Priorities(false)));
  menu.Items.Add("Restore author defaults",null,(s,e)=>Guard(()=>Priorities(true)));
  list.ContextMenuStrip=menu;
  Btn("Save",612,664,108,()=>Save(false)).Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
  Btn("Save && Launch MW5",730,664,214,()=>Save(true),true).Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
  FormClosing+=(s,e)=>{if(!test&&dirty&&!Ask("Close without saving your mod changes?"))e.Cancel=true;};
  RefreshFile();ProfileNames();if(!test)Shown+=(s,e)=>CheckUpdates(false);
 }
 static J WorkshopEntry(string folder){
  string manifest=Path.Combine(folder,"mod.json"),paks=Path.Combine(folder,"Paks");
  if(!File.Exists(manifest)||!Directory.Exists(paks))throw new Exception("Download incomplete: mod.json or Paks folder missing.");
  var meta=Read(manifest);decimal priority;
  if(meta==null||String.IsNullOrWhiteSpace(Str(meta,"displayName"))||!meta.ContainsKey("defaultLoadOrder")||!decimal.TryParse(Convert.ToString(meta["defaultLoadOrder"],System.Globalization.CultureInfo.InvariantCulture),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out priority))throw new Exception("Mod metadata or default priority missing.");
  var paths=Directory.GetFiles(paks,"*.pak",SearchOption.AllDirectories).OrderBy(p=>p,StringComparer.OrdinalIgnoreCase).ToArray();
  if(paths.Length==0||paths.Any(p=>new FileInfo(p).Length==0))throw new Exception("Download incomplete: missing or empty PAK file.");
  return new J{{"bEnabled",false},{"cachedPakPaths",paths.Select(p=>p.Replace('\\','/')).ToArray()},{"defaultLoadOrder",priority}};
 }
 List<Mod> DiscoverWorkshop(J entries){
  var result=new List<Mod>();discoveryGaps=0;
  if(!Directory.Exists(WorkshopRoot)){discoveryGaps=1;return result;}
  foreach(string folder in Directory.GetDirectories(WorkshopRoot)){
   string id=Path.GetFileName(folder);
   if(id.Length==0||!id.All(c=>c>='0'&&c<='9')||entries.ContainsKey(id))continue;
   try{var mod=new Mod(id,WorkshopEntry(folder));if(mod.state!="Installed")throw new Exception("Download incomplete.");mod.discovered=true;mod.info="New Workshop download; check to enable, then Save to register.\r\n"+mod.info;result.Add(mod);}
   catch(Exception){discoveryGaps++;}
  }
  return result;
 }
 void RefreshSplash(){
  if(game==null)return;
  var state=ReadSplash(MoviesPath);
  splash.Enabled=state!=SplashState.Unavailable;
  splash.CheckState=state==SplashState.Disabled?CheckState.Checked:state==SplashState.Enabled?CheckState.Unchecked:CheckState.Indeterminate;
  hover.SetToolTip(splash,state==SplashState.Unavailable?"Missing or duplicate video files. Resolve the originals/.bak copies in the Movies folder.":state==SplashState.Mixed?"Some videos are disabled. Click to disable all three.":"Changes apply immediately by renaming only the three startup videos. Uncheck to restore.");
  location.Text=game;hover.SetToolTip(location,game);
 }
 void ChangeGame(){
  if(dirty&&!Ask("Discard unsaved mod changes and select a different game folder?"))return;
  ClosedGame();string next=SelectGame(game);if(next==null||next.Equals(game,StringComparison.OrdinalIgnoreCase))return;
  string old=game;SetGame(next);
  try{RefreshFile();Write(LocationFile,game);}
  catch{SetGame(old);RefreshFile();throw;}
 }
 void RefreshFile(){
  string raw=File.ReadAllText(file);J root=json.Deserialize<J>(raw);
  var entries=Mods(root);var next=entries.Select(k=>new Mod(k.Key,(J)k.Value)).Concat(DiscoverWorkshop(entries)).OrderBy(m=>m.name).ToList();
  original=raw;mods=next;index=IndexAssets(mods);Text="MW5 Mod Manager v"+ManagerVersion+"   |   MW5 "+Str(root,"gameVersion");Render();RefreshSplash();
 }
 bool descending=false;
 void ToggleOrder(){
  descending=!descending;
  list.Columns[1].Text=descending?"Load order \u2193":"Load order \u2191";
  Render();
 }
 void Render(){
  foreach(var m in mods){m.shared=0;m.light=Color.White;}
  SetTip("");currentHits=Matches(false);
  foreach(var hit in currentHits)foreach(var m in hit.owners){
   if(hit.comparison=="Different")m.light=Color.FromArgb(255,85,88);
   else if(hit.comparison=="Unknown"&&m.light==Color.FromArgb(60,222,142))m.light=Color.White;
   else if(hit.comparison=="Identical"&&m.shared==0)m.light=Color.FromArgb(60,222,142);
   m.shared++;
  }
  busy=true; list.BeginUpdate();list.Items.Clear();
  var visible=mods.Where(x=>(x.name+" "+x.id).IndexOf(filter.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0)
   .OrderBy(x=>!x.on||x.remove||x.state=="Missing").ThenBy(x=>!x.order.HasValue)
   .ThenBy(x=>descending?-x.order:x.order).ThenBy(x=>x.name,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.id);
  foreach(var m in visible){
   string priority=(m.order.HasValue?m.order.Value.ToString("G29"):"?")+(m.order!=m.originalOrder?" *":"");
   string count=!m.on||m.remove?"-":m.state!="Installed"||m.assets.Count==0?"Unknown":m.shared.ToString()+(m.gap==null?"":"+");
   var row=new ListViewItem(new[]{m.name,priority,m.ver??"",m.remove?"Remove on save":m.discovered?(m.on?"New - pending":"New download"):m.state=="Installed"&&!m.on?"Disabled":m.state,m.id,count});
   row.UseItemStyleForSubItems=false;
   row.Tag=m;row.Checked=m.on;row.ToolTipText=(m.order!=m.originalOrder?"Pending priority: "+m.order+"\r\n":"")+m.info;row.ForeColor=m.state!="Installed"?Color.SandyBrown:m.on?Color.White:Color.FromArgb(169,184,199);
   for(int col=1;col<5;col++)row.SubItems[col].ForeColor=row.ForeColor;if(m.on&&!m.remove&&m.state=="Installed")row.SubItems[1].ForeColor=mint;if(m.discovered)row.SubItems[3].ForeColor=mint;
   m.row=row;list.Items.Add(row);
  }
  list.EndUpdate();busy=false;UpdateStatus();
 }
  class Hit{
  public string path,reason;
  public int rank;
  public Mod[] owners;
  public string comparison="Unknown",evidence="Content unavailable. Reload after checking the PAK files.";
  public string Level{get{return comparison=="Identical"?"None":new[]{"Low","Review","High"}[rank];}}
  public void Compare(){
   comparison="Unknown";evidence="No verified content for one or more mods.";
   if(owners.Any(m=>!m.content.ContainsKey(path)))return;
   var groups=owners.Select(m=>m.content[path].digests).ToArray();
   string main=Path.GetExtension(path);
   if(groups.Any(g=>!g.ContainsKey(main)))return;
   var reasons=new List<string>();bool different=false,unknown=false;
   foreach(string ext in groups.SelectMany(g=>g.Keys).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x)){
    var present=groups.Where(g=>g.ContainsKey(ext)).Select(g=>g[ext]).ToArray();
    string result;
    if(present.Length!=groups.Length){different=true;result="missing from some copies";}
    else if(present.Where(v=>v!=null).Distinct().Count()>1){different=true;result="different";}
    else if(present.Any(v=>v==null)){unknown=true;result="unverified";}
    else result="identical";
    reasons.Add(ext+" "+result);
   }
   comparison=different?"Different":unknown?"Unknown":"Identical";evidence=String.Join("   /   ",reasons);
  }
  public string Result{
   get{
    if(owners.Any(m=>!m.order.HasValue))return "Unknown order";
    var last=owners.Last();
    return owners.Count(m=>m.order==last.order)>1?"Tied at "+last.order:last.name+" ("+last.order+")";
   }
  }
  public string Members{get{return String.Join("\r\n",owners.Select(m=>"  "+(m.order.HasValue?m.order.ToString():"?")+"    "+m.name+(m.on?"":"  [disabled]")));}}
 }
 Dictionary<string,List<Mod>> index;
 static Dictionary<string,List<Mod>> IndexAssets(IEnumerable<Mod> source){
  var map=new Dictionary<string,List<Mod>>(StringComparer.OrdinalIgnoreCase);
  foreach(var m in source)foreach(var path in m.assets){
   List<Mod> owners;
   if(!map.TryGetValue(path,out owners))map.Add(path,owners=new List<Mod>());
   owners.Add(m);
  }
  var shared=map.Where(k=>k.Value.Count>1).ToDictionary(k=>k.Key,k=>k.Value,StringComparer.OrdinalIgnoreCase);
  return shared;
 }
 static Hit Rating(string path){
  var h=new Hit{path=path,rank=1,reason="Unclassified asset. Check the mod descriptions."};
  string p=path.ToLowerInvariant(),n=Path.GetFileNameWithoutExtension(p);
  Func<string,bool> isName=pattern=>System.Text.RegularExpressions.Regex.IsMatch(n,pattern);
  Func<string,bool> inFolder=pattern=>System.Text.RegularExpressions.Regex.IsMatch(p,pattern);
  if(isName(@"(^|_)(bp|wbp|bpi|bfl|abp|blueprint|functionlibrary)(_|$)|blueprint|functionlibrary|gamemode|gameinstance|controller$|manager$|subsystem$|travelplanner|timelineevent|arcaction")||inFolder(@"/(blueprints|functions|scripts|timelineevents|behavior trees|behaviortrees)/")){
   h.rank=2;h.reason="Blueprint or logic-related name or folder. Check for competing behavior.";
  }else if(isName(@"^(t|m|mi|mic|sm|sk|tex|ico)_|_(t|tex|m|mi|mti|mtl|stm|sm|sk|icon|logo|diffuse|normal|albedo|texture)$")||inFolder(@"/(textures|materials|icons|meshes|portraits|decals|art|logos|sprites)/|\.(png|jpg|dds|tga|bmp)$")){
   h.rank=0;h.reason="Likely visual asset based on its name or folder. Check which appearance you prefer.";
  }else if(inFolder(@"/(campaign|missions|gameplay|ai|abilities|rules|progression|contracts)/")||isName(@"weaponstats|damagetable|missiongenerator|factionstanding")){
   h.rank=2;h.reason="Likely gameplay data or campaign logic. Check for rules or progression changes.";
  }else if(inFolder(@"/(ui|widgets|hud)/")||isName(@"widget|listitem|screen$")){
   h.reason="Interface asset. It may contain both visuals and interactive behavior.";
  }
  return h;
 }
 List<Hit> Matches(bool includeOff){
  var hits=new List<Hit>();
  var work=new Dictionary<Mod,List<string>>();
  foreach(var entry in index){
   if(!includeOff&&entry.Value.Count(m=>m.on&&!m.remove)<2)continue;
   var owners=entry.Value.Where(m=>!m.remove&&m.state=="Installed"&&(includeOff||m.on)).OrderBy(m=>m.order).ThenBy(m=>m.name).ToArray();
   if(owners.Length<2)continue;
   var hit=Rating(entry.Key);hit.owners=owners;hits.Add(hit);
   foreach(var m in owners.Where(x=>x.pakOK&&!x.content.ContainsKey(entry.Key))){
    if(!work.ContainsKey(m))work.Add(m,new List<string>());
    work[m].Add(entry.Key);
   }
  }
  var budget=new Budget();
  foreach(var pair in work)pair.Key.CompareFiles(pair.Value,budget);
  foreach(var hit in hits)hit.Compare();
  return hits.OrderBy(h=>h.comparison=="Identical").ThenByDescending(h=>h.rank).ThenBy(h=>h.path).ToList();
 }
 static string NameComparison(Hit h){
  var sets=h.owners.Select(m=>m.Names(h.path)).ToArray();
  if(sets.Any(s=>s==null))return "Comparison unavailable. Each mod needs a readable, uncompressed asset header under 2 MiB.";
  var result=new StringBuilder();
  result.AppendLine(Path.GetFileName(h.path)).AppendLine("Names found in only one copy may suggest what each mod changes. They cannot confirm function behavior or a crash cause.").AppendLine();
  for(int i=0;i<sets.Length;i++){
   var unique=sets[i].Where(w=>!sets.Where((s,j)=>j!=i).Any(s=>s.Contains(w))).OrderBy(w=>w).ToList();
   result.AppendLine(h.owners[i].name+"    /    "+unique.Count+" unique names");
   result.AppendLine(String.Join("\r\n",unique.Take(250)));
   if(unique.Count>250)result.AppendLine("Showing the first 250.");
   result.AppendLine();
  }
  return result.ToString();
 }
 void ShowAssets(Mod selected){
  using(var f=new Form{Text="MW5   /   Asset overlaps",ClientSize=new Size(960,642),MinimumSize=new Size(976,635),StartPosition=FormStartPosition.CenterParent,BackColor=bg,ForeColor=Color.White,Font=Font}){
   var title=new Label{Left=18,Top=14,Width=920,Height=30,Font=new Font("Segoe UI",13,FontStyle.Bold),ForeColor=mint};
   var find=new TextBox{Left=92,Top=54,Width=242,Text=selected==null?"":selected.name};
   var include=new CheckBox{Text="Include disabled mods",Left=350,Top=53,Width=195,Height=27,Checked=selected!=null&&!selected.on};
   var table=new ListView{Left=18,Top=96,Width=924,Height=232,BackColor=panel,ForeColor=Color.White,View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,BorderStyle=BorderStyle.None,Anchor=bottom|AnchorStyles.Top|AnchorStyles.Right,ShowItemToolTips=true};
   table.Columns.Add("Content",107);table.Columns.Add("Attention",94);table.Columns.Add("Shared asset",319);table.Columns.Add("Mods",62);table.Columns.Add("Likely precedence",305);
   var detail=new TextBox{Left=18,Top=340,Width=924,Height=153,BackColor=panel,ForeColor=Color.White,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,Anchor=bottom|AnchorStyles.Right};
   var missing=new TextBox{Left=18,Top=504,Width=924,Height=72,BackColor=bg,ForeColor=Color.SandyBrown,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,Anchor=bottom|AnchorStyles.Right};
   var hint=new Label{Left=18,Top=585,Width=924,Height=52,Anchor=bottom|AnchorStyles.Right,ForeColor=pale,Text="Red means different content. Green means all copies match. White means no comparison or incomplete results.\r\nA difference alone does not prove a conflict. Higher numbers load later. Clear Search to see all mods."};
   var copy=new Button{Text="Copy details",Left=798,Top=48,Width=144,Height=36,BackColor=panel,FlatStyle=FlatStyle.Flat};
   var compare=new Button{Text="Compare asset names",Left=562,Top=48,Width=222,Height=36,BackColor=panel,FlatStyle=FlatStyle.Flat};
   f.Controls.Add(compare);
   compare.Click+=(s,e)=>Guard(()=>{
    if(table.SelectedItems.Count==0){detail.Text="Select a shared asset first.";return;}
    var hit=(Hit)table.SelectedItems[0].Tag;
    using(var view=new Form{Text="Names inside each asset",StartPosition=FormStartPosition.CenterParent,Size=new Size(740,565)}){
     var box=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Font=Font,BackColor=panel,ForeColor=Color.White,Text=NameComparison(hit)};
     view.Controls.Add(box);box.Select(0,0);view.ShowDialog(f);
    }
   });
   var searchLabel=new Label{Text="Search",Left=18,Top=57,AutoSize=true};
   f.Controls.AddRange(new Control[]{title,searchLabel,find,include,copy,table,detail,missing,hint});
   Action alignSearch=()=>{
    int left=searchLabel.Right+10;
    find.SetBounds(left,find.Top,Math.Max(1,include.Left-16-left),find.Height);
    searchLabel.Top=find.Top+(find.Height-searchLabel.Height)/2;
   };
   searchLabel.SizeChanged+=(s,e)=>alignSearch();
   alignSearch();
   copy.Click+=(s,e)=>Guard(()=>Clipboard.SetText(title.Text+"\r\n"+detail.Text+"\r\n"+missing.Text));
   Action describe=()=>{
    if(table.SelectedItems.Count==0)return;
    Hit h=(Hit)table.SelectedItems[0].Tag;
    detail.Text=h.path+"\r\n"+h.comparison+"   /   "+h.evidence+"\r\n"+(h.comparison=="Identical"?"Matching payloads. No priority change needed for this asset.":h.Level+"   /   "+h.reason)+"\r\n"+(include.Checked?"Preview if all enabled":"Current selection")+"   /   "+h.Result+"\r\nLoad order, first to last\r\n"+h.Members;
   };
   table.SelectedIndexChanged+=(s,e)=>describe();
   Action fill=()=>{
    bool all=include.Checked;string query=find.Text.Trim();
    var hits=Matches(all);
    var filtered=hits.Where(h=>h.path.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||h.owners.Any(m=>(m.name+" "+m.id).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
    title.Text=(all?"All installed (preview)":"Enabled mods")+"    /    "+filtered.Count+" of "+hits.Count+" shared assets    /    "+filtered.Count(h=>h.comparison=="Different")+" different    /    "+filtered.Count(h=>h.comparison=="Identical")+" identical    /    "+filtered.Count(h=>h.comparison=="Unknown")+" unknown";
    table.BeginUpdate();table.Items.Clear();detail.Text=hits.Count==0?"No shared paths found in available manifests.":"No matching shared paths. Clear the search to see all results.";
    foreach(var h in filtered){
     var item=new ListViewItem(new[]{h.comparison,h.Level,Path.GetFileName(h.path),h.owners.Length.ToString(),h.Result}){Tag=h,ToolTipText=h.path+"\r\n"+h.evidence+"\r\n"+h.Members,UseItemStyleForSubItems=false};
     item.ForeColor=h.comparison=="Identical"?mint:h.comparison=="Unknown"?pale:Color.SandyBrown;
     item.SubItems[1].ForeColor=h.comparison=="Identical"?pale:h.rank==2?Color.LightSalmon:h.rank==1?Color.Khaki:mint;
     for(int i=2;i<5;i++)item.SubItems[i].ForeColor=Color.White;
     table.Items.Add(item);
    }
    table.EndUpdate();
    if(table.Items.Count>0){table.Items[0].Selected=true;describe();}
    var scope=mods.Where(m=>!m.remove&&(all||m.on)).ToList();
    var gaps=scope.Where(m=>m.gap!=null||m.state!="Installed").ToList();
    missing.Text=scope.Count(m=>m.pakOK)+" of "+scope.Count+" mods scanned from PAK indexes (.uasset and .umap)."+(scope.Any(m=>!m.pakOK&&m.gap==null)?"  Manifest fallback: "+String.Join(", ",scope.Where(m=>!m.pakOK&&m.gap==null).Select(m=>m.name)):"")+(gaps.Count==0?"":"  Coverage gaps: "+String.Join(", ",gaps.Select(m=>m.name+" ("+(m.state=="Installed"?m.gap:m.state)+")")));
   };
   find.TextChanged+=(s,e)=>fill();include.CheckedChanged+=(s,e)=>fill();f.Shown+=(s,e)=>fill();
   if(test){
    var handle=table.Handle;fill();f.PerformLayout();
    Check(searchLabel.Right+8<=find.Left&&find.Right+8<=include.Left,"search spacing");
    if(selected!=null&&selected.id=="3501217348"){
     using(var img=new Bitmap(f.ClientSize.Width,54)){
      using(var graphics=Graphics.FromImage(img))graphics.Clear(bg);
      foreach(Control c in new Control[]{find,searchLabel,include,compare,copy}){
       var controlHandle=c.Handle;
       c.DrawToBitmap(img,new Rectangle(c.Left,c.Top-40,c.Width,c.Height));
      }
      img.Save(Path.Combine(Path.GetDirectoryName(data),"search.png"));
     }
    }
    Check(table.Items.Count>0&&detail.Text.Contains("MechSelectListItem"),"overlap view");
    include.Checked=true;find.Text="MechSelectListItem";Check(table.Items.Count==1,"overlap filter");return;
   }
   f.ShowDialog(this);
  }
 }
 void UpdateStatus(){
  int changes=mods.Count(m=>m.on!=m.orig||m.remove||m.order!=m.originalOrder);dirty=changes>0;
  summary.Text=mods.Count(m=>m.on&&!m.remove)+" enabled     /     "+mods.Count(m=>!m.remove)+" listed     /     "+mods.Count(m=>m.state!="Installed"&&!m.remove)+" need attention";
  int newly=mods.Count(m=>m.discovered);string notice=(newly>0?"   /   "+newly+" new Workshop download(s)":"")+(discoveryGaps>0?"   /   "+discoveryGaps+" incomplete or unreadable Workshop entries":"");
  status.Text=(dirty?changes+" pending changes. Save to apply.":(descending?"Last to first":"First to last")+"   /   Disabled mods below   /   Click Load order to reverse")+notice;
 }
 void Nudge(int delta){
  if(list.SelectedItems.Count!=1)throw new Exception("Select a mod name first.");
  var m=(Mod)list.SelectedItems[0].Tag;
  NudgeMod(m,delta);
 }
 void NudgeMod(Mod m,int delta){
  if(m.remove||m.state!="Installed"||!m.order.HasValue)throw new Exception("Select an installed mod with a known priority.");
  decimal next=m.order.Value+delta;
  var ties=mods.Where(x=>x!=m&&x.on&&!x.remove&&x.order==next).Select(x=>x.name).ToArray();
  if(ties.Length>0&&!test&&!Ask("Priority "+next+" is shared with "+String.Join(", ",ties)+". Stage the change anyway?"))return;
  m.order=next;Render();m.row.Selected=true;m.row.Focused=true;m.row.EnsureVisible();
  status.Text=m.name+"   /   Priority "+next+(ties.Length>0?"   /   Shared priority":"")+(dirty?"   /   Save to apply":"   /   No pending changes");
 }
 void Priorities(bool reset){
  var active=mods.Where(m=>!m.remove&&m.state=="Installed"&&(reset||m.on)).OrderBy(m=>m.order).ThenBy(m=>m.name,StringComparer.OrdinalIgnoreCase).ThenBy(m=>m.id).ToList();
  if(!reset&&mods.Any(m=>m.on&&!m.remove&&(!m.order.HasValue||m.state!="Installed")))throw new Exception("Check enabled mod files and missing priorities before renumbering.");
  var proposed=new Dictionary<Mod,decimal>();
  decimal? last=null;
  foreach(var m in active){
   if(reset&&!m.authorOrder.HasValue)continue;
   decimal next=reset?m.authorOrder.Value:m.order.Value;
   if(!reset&&last.HasValue&&next<=last.Value)next=last.Value+1;
   last=next;
   if(next!=m.order)proposed.Add(m,next);
  }
  if(proposed.Count==0){status.Text=reset?"Already using the available author defaults.":"Enabled mods already have distinct priorities.";return;}
  string title=reset?"Restore published priorities for installed mods, including disabled mods?":"Give enabled mods unique numbers in first-to-last order? Ties use alphabetical order. Mods still run together.";
  string preview=String.Join("\r\n",proposed.Take(18).Select(pair=>pair.Key.name+"    "+pair.Key.order+"  ->  "+pair.Value));
  if(!test&&!Ask(title+"\r\n\r\n"+preview+(proposed.Count>18?"\r\n... and "+(proposed.Count-18)+" more":"")+"\r\n\r\nStage these changes? Save applies them. Reload discards them."))return;
  foreach(var pair in proposed)pair.Key.order=pair.Value;
  filter.Clear();descending=false;list.Columns[1].Text="Load order \u2191";Render();
 }
 void Prune(){
  var missing=mods.Where(m=>m.state=="Missing"&&!m.remove).ToList();
  if(missing.Count==0){status.Text="No missing Workshop mods found.";return;}
  if(Ask("Remove these missing entries on the next save?\r\n\r\n"+String.Join("\r\n",missing.Select(m=>m.name)))){
   missing.ForEach(m=>m.remove=true);Render();
  }
 }
 string Presets{get{return Path.Combine(data,"Profiles");}}
 void ProfileNames(){
  string name=profiles.Text;profiles.Items.Clear();
  if(Directory.Exists(Presets))foreach(var p in Directory.GetFiles(Presets,"*.json"))profiles.Items.Add(Path.GetFileNameWithoutExtension(p));
  profiles.Text=name;
 }
 string Preset(){
  string n=profiles.Text.Trim();
  if(n.Length<1||n.Length>70||n.IndexOfAny(Path.GetInvalidFileNameChars())>=0||n.EndsWith("."))throw new Exception("Enter a valid profile name first.");
  return Path.Combine(Presets,n+".json");
 }
 void SaveProfile(){
  string p=Preset();if(File.Exists(p)&&!Ask("Replace the saved profile?"))return;
  Write(p,ProfileJson());
  ProfileNames();status.Text="Profile saved. The game configuration is unchanged.";
 }
 string ProfileJson(){
  var included=mods.Where(m=>!m.remove).ToArray();
  return json.Serialize(new {format="MW5Manager.Profile",schemaVersion=1,gameId=784080,gameVersion=Str(Read(file),"gameVersion"),exportedUtc=DateTime.UtcNow.ToString("o"),enabled=included.ToDictionary(m=>m.id,m=>m.on),priorities=included.Where(m=>m.order.HasValue).ToDictionary(m=>m.id,m=>m.order.Value),metadata=included.ToDictionary(m=>m.id,m=>new {name=m.name,version=m.ver??""})});
 }
 class ProfileData{
  public J raw,enabled,priorities,metadata;
 }
 static ProfileData DecodeProfile(string value){
  J raw=json.Deserialize<J>(value);
  if(raw==null)throw new Exception("Not a valid MW5 profile.");
  if(raw.ContainsKey("format")&&(Str(raw,"format")!="MW5Manager.Profile"||Str(raw,"schemaVersion")!="1"||Str(raw,"gameId")!="784080"))throw new Exception("Unsupported profile format, version or game.");
  if(raw.ContainsKey("enabled")&&!(raw["enabled"] is J))throw new Exception("Invalid enabled-mod list.");
  if(raw.ContainsKey("priorities")&&!(raw["priorities"] is J))throw new Exception("Invalid priority list.");
  var enabled=raw.ContainsKey("enabled")?(J)raw["enabled"]:raw;
  var priorities=raw.ContainsKey("priorities")?(J)raw["priorities"]:new J();
  if(enabled.Count==0||enabled.Any(k=>String.IsNullOrWhiteSpace(k.Key)||!(k.Value is bool)))throw new Exception("Profile must contain valid mod IDs and enabled/disabled values.");
  foreach(var k in priorities){
   decimal n;
   if(!enabled.ContainsKey(k.Key)||!(k.Value is int||k.Value is long||k.Value is decimal||k.Value is double)||!decimal.TryParse(Convert.ToString(k.Value,System.Globalization.CultureInfo.InvariantCulture),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out n))throw new Exception("Invalid load priority for "+k.Key+".");
  }
  return new ProfileData{raw=raw,enabled=enabled,priorities=priorities,metadata=raw.ContainsKey("metadata")?raw["metadata"] as J??new J():new J()};
 }
 static ProfileData ReadProfile(string path){
  if(new FileInfo(path).Length>4*1024*1024)throw new Exception("Profile exceeds the 4 MB limit.");
  return DecodeProfile(File.ReadAllText(path));
 }
 string ProfileModName(ProfileData profile,string id){
  J meta=profile.metadata.ContainsKey(id)?profile.metadata[id] as J:null;
  return meta!=null&&Str(meta,"name").Length>0?Str(meta,"name")+" ("+id+")":id;
 }
 string ProfilePreview(ProfileData profile){
  var local=new HashSet<string>(mods.Select(m=>m.id));
  var missing=profile.enabled.Keys.Where(id=>!local.Contains(id)).ToArray();
  var unlisted=mods.Count(m=>!profile.enabled.ContainsKey(m.id));
  var unavailable=mods.Where(m=>m.state!="Installed"&&profile.enabled.ContainsKey(m.id)&&(bool)profile.enabled[m.id]).ToArray();
  return profile.enabled.Count+" mods in profile; "+profile.enabled.Count(k=>(bool)k.Value)+" enabled.\r\n"+(profile.enabled.Count-missing.Length)+" matched locally. "+missing.Length+" not listed locally.\r\n"+unavailable.Length+" requested enabled mod(s) have missing or unverified files.\r\n"+unlisted+" local mod(s) not in the profile will retain their current settings."+(missing.Length==0?"":"\r\n\r\nNot listed locally:\r\n"+String.Join("\r\n",missing.Take(12).Select(id=>ProfileModName(profile,id)))+(missing.Length>12?"\r\n... and "+(missing.Length-12)+" more":""));
 }
 void StageProfile(ProfileData profile){
  foreach(var m in mods){m.remove=false;if(profile.enabled.ContainsKey(m.id))m.on=(bool)profile.enabled[m.id];if(profile.priorities.ContainsKey(m.id))m.order=Convert.ToDecimal(profile.priorities[m.id]);}
  Render();status.Text="Profile staged. "+mods.Count(m=>!profile.enabled.ContainsKey(m.id))+" unlisted mods kept. Save to apply.";
 }
 string UniqueImportedName(string candidate){
  if(candidate.EndsWith(".mw5profile",StringComparison.OrdinalIgnoreCase))candidate=candidate.Substring(0,candidate.Length-11);
  candidate=new string(candidate.Where(c=>!Path.GetInvalidFileNameChars().Contains(c)).ToArray()).Trim().TrimEnd('.');
  if(candidate.Length==0)candidate="Imported profile";
  if(candidate.Length>55)candidate=candidate.Substring(0,55).TrimEnd('.',' ');
  string name=candidate;int suffix=2;
  while(File.Exists(Path.Combine(Presets,name+".json")))name=candidate+" ("+suffix+++")";
  return name;
 }
 void StoreImportedProfile(ProfileData profile,string name){
  string destination=Path.Combine(Presets,name+".json");
  if(File.Exists(destination))throw new Exception("Profile name already exists. Import again to choose a unique name.");
  Write(destination,json.Serialize(profile.raw));profiles.Text=name;ProfileNames();StageProfile(profile);
 }
 void ImportProfile(){
  using(var dialog=new OpenFileDialog{Title="Import MW5 profile",Filter="MW5 profiles (*.mw5profile.json;*.json)|*.mw5profile.json;*.json",CheckFileExists=true,Multiselect=false,RestoreDirectory=true}){
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   var profile=ReadProfile(dialog.FileName);string name=UniqueImportedName(Path.GetFileNameWithoutExtension(dialog.FileName));
   if(!Ask("Import as "+name+"?\r\n\r\n"+ProfilePreview(profile)+"\r\n\r\n"+(dirty?"This replaces pending selections and clears pending removals.\r\n":"")+"The profile will be saved locally and staged. Game settings do not change until Save. Missing mods are not downloaded."))return;
   StoreImportedProfile(profile,name);
  }
 }
 void ExportProfile(){
  string name=profiles.Text.Trim();if(name.Length==0||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)name="MW5 profile";
  using(var dialog=new SaveFileDialog{Title="Export current staged MW5 profile",Filter="MW5 profile (*.mw5profile.json)|*.mw5profile.json",DefaultExt="mw5profile.json",AddExtension=true,OverwritePrompt=true,RestoreDirectory=true,FileName=name+".mw5profile.json"}){
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   string target=Path.GetFullPath(dialog.FileName);
   if(target.StartsWith(Path.GetFullPath(game).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)||target.StartsWith(Path.GetFullPath(data).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))throw new Exception("Export to a separate folder, not the game or internal manager settings folder.");
   Write(target,ProfileJson());status.Text="Current staged profile exported. Game settings unchanged.";
  }
 }
 void LoadProfile(){
  var profile=ReadProfile(Preset());
  if(!test&&dirty&&!Ask("Replace unsaved selections with this profile?"))return;
  StageProfile(profile);
 }
 static void ClosedGame(){
  if(!test&&Process.GetProcesses().Any(p=>(p.ProcessName.StartsWith("MechWarrior",StringComparison.OrdinalIgnoreCase)||p.ProcessName.StartsWith("MW5Mercs",StringComparison.OrdinalIgnoreCase))))throw new Exception("Close MW5 before saving or launching.");
 }
 void Save(bool launch){
  ClosedGame();
  if(File.ReadAllText(file)!=original)throw new Exception("MW5 settings changed on disk. Reload before saving.");
  if(mods.Any(m=>m.on&&!m.remove&&m.state!="Installed")&&!Ask("Some enabled mods have missing or unverified files. Continue?"))return;
  if(dirty){
   var root=json.Deserialize<J>(original);var entries=Mods(root);
   foreach(var m in mods){
    if(m.remove){entries.Remove(m.id);continue;}
    if(m.discovered){
     if(!m.on&&m.order==m.originalOrder)continue;
     var entry=WorkshopEntry(Path.Combine(WorkshopRoot,m.id));
     entry["defaultLoadOrder"]=m.order.Value;entries.Add(m.id,entry);
    }
    ((J)entries[m.id])["bEnabled"]=m.on;
    if(!m.remove&&m.order!=m.originalOrder){
     J entry=(J)entries[m.id];entry["defaultLoadOrder"]=m.order.Value;
     if(entry.ContainsKey("loadOrder"))entry["loadOrder"]=m.order.Value;
    }
   }
   string value=json.Serialize(root);
   if(Mods(json.Deserialize<J>(value)).Count!=mods.Count(m=>!m.remove&&(!m.discovered||m.on||m.order!=m.originalOrder)))throw new Exception("Invalid mod list.");
   if(!File.Exists(file+".org"))File.Copy(file,file+".org",false);
   if(mods.Any(m=>m.order!=m.originalOrder))Write(Path.Combine(data,"OrderBackups",DateTime.UtcNow.Ticks+".json"),original);
   Write(Path.Combine(data,"Previous.json"),original);
   ClosedGame();if(File.ReadAllText(file)!=original)throw new Exception("Settings changed. Reload first.");
   Write(file,value);RefreshFile();
  }
  Snapshot(launch);
  status.Text="Settings saved. Original .org backup preserved.";
  if(launch&&!test){Process.Start(new ProcessStartInfo("steam://rungameid/784080"){UseShellExecute=true});status.Text="Launch requested through Steam. Close MW5 before saving further changes.";}
 }
 void Snapshot(bool launch){
  var snap=new J{{"kind",launch?"Launch requested":"Saved configuration"},{"enabled",mods.Where(m=>m.on&&!m.remove).OrderBy(m=>m.order).ThenBy(m=>m.name).Select(m=>m.name).ToArray()},{"priorities",mods.ToDictionary(m=>m.id,m=>m.order)}};
  Write(Path.Combine(data,"History",DateTime.UtcNow.Ticks.ToString()+".json"),json.Serialize(snap));
 }

 string Report(){
  var result=new StringBuilder();string history=Path.Combine(data,"History");
  var records=Directory.Exists(history)?Directory.GetFiles(history,"*.json").OrderByDescending(p=>p).ToArray():new string[0];
  if(!Directory.Exists(crashes))return "No crash reports found.";
  foreach(var p in Directory.GetFiles(crashes,"CrashContext.runtime-xml",SearchOption.AllDirectories).OrderByDescending(p=>File.GetLastWriteTimeUtc(p)).Take(40)){
   try{
    var doc=new XmlDocument{XmlResolver=null};doc.Load(p);
    var r=doc.SelectSingleNode("//RuntimeProperties");DateTime dt=File.GetLastWriteTimeUtc(p);
    int seconds=int.Parse(r["SecondsSinceStart"].InnerText);var start=dt.AddSeconds(-seconds);
    result.AppendLine(dt.ToLocalTime().ToString("ddd, MMM d  yyyy   h:mm:ss tt")+"    |    Runtime "+TimeSpan.FromSeconds(seconds));
    result.AppendLine(r["ErrorMessage"].InnerText.Trim());
    string stack=r["PCallStack"]==null?"":r["PCallStack"].InnerText;
    var frames=stack.Split('\n').Where(l=>l.Contains("MechWarrior-Win64-Shipping")).Select(l=>l.Split('+').Last().Trim()).ToArray();
    if(frames.Length>0){
     using(var hash=System.Security.Cryptography.SHA256.Create()){
      string sig=BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(String.Join(",",frames)))).Replace("-","").Substring(0,12);
      result.AppendLine("Game stack "+sig+"   /   "+frames.Length+" frames   /   "+(stack.Contains("Trainer_")?"Trainer in stack":"No trainer in stack"));
     }
    }
    string prior=records.FirstOrDefault(rec=>File.GetLastWriteTimeUtc(rec)<=start.AddSeconds(1));
    if(prior==null)result.AppendLine("No recorded mod list for this session.");
    else{
     var snap=Read(prior);result.AppendLine("Last manager record before session: "+Str(snap,"kind")+" at "+File.GetLastWriteTime(prior)+" (actual loaded mods unverified)");
     result.AppendLine(String.Join(", ",((System.Collections.IEnumerable)snap["enabled"]).Cast<object>()));
    }
    result.AppendLine();
   }catch(Exception e){result.AppendLine("Report unavailable: "+e.Message);}
  }
  return result.Length>0?result.ToString():"No crash reports found.";
 }
 void History(){
  using(var f=new Form{Text="MW5   /   Crash history   -   matching stack IDs indicate matching game offsets",Size=new Size(890,600),StartPosition=FormStartPosition.CenterParent}){
   var t=new TextBox{Multiline=true,ReadOnly=true,BackColor=bg,ForeColor=Color.White,Font=new Font("Segoe UI",11),Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,Text=Report()};
   t.Select(0,0);f.Controls.Add(t);f.ShowDialog(this);
  }
 }
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
 static void PortableTest(string path){
  test=true;Directory.CreateDirectory(path);data=Path.Combine(path,"Settings");
  string steam=Path.Combine(path,"Steam"),lib=Path.Combine(path,"Library On Another Drive"),apps=Path.Combine(lib,"steamapps");
  string dest=Path.Combine(apps,"common","Custom MW5 Install");
  Directory.CreateDirectory(Path.Combine(steam,"steamapps"));Directory.CreateDirectory(Path.Combine(dest,@"MW5Mercs\Mods"));Directory.CreateDirectory(Path.Combine(dest,@"MW5Mercs\Content\Movies"));
  File.Copy(Application.ExecutablePath,Path.Combine(dest,"MechWarrior.exe"));File.WriteAllText(ModListPath(dest),"{\"gameVersion\":\"fixture\",\"modStatus\":{}}");
  string quoted=lib.Replace("\\","\\\\");
  File.WriteAllText(Path.Combine(steam,@"steamapps\libraryfolders.vdf"),"\"libraryfolders\"\n{\n\"1\"\n{\n\"path\" \""+quoted+"\"\n}\n}");
  File.WriteAllText(Path.Combine(apps,"appmanifest_784080.acf"),"\"AppState\"\n{\n\"appid\" \"784080\"\n\"installdir\" \"Custom MW5 Install\"\n}");
  Check(FindGames(new[]{steam}).SequenceEqual(new[]{dest}),"secondary library and custom install name");
  File.WriteAllText(Path.Combine(steam,@"steamapps\libraryfolders.vdf"),"\"LibraryFolders\"\n{\n\"1\" \""+quoted+"\"\n}");
  Check(FindGames(new[]{steam}).SequenceEqual(new[]{dest}),"legacy library discovery");
  SetGame(dest);Check(WorkshopRoot==Path.Combine(apps,@"workshop\content\784080")&&file==ModListPath(dest),"portable paths");
  Write(LocationFile,dest);game=null;file=null;Check(ResolveGame(false)&&game==dest,"remembered folder");
  foreach(string name in SplashNames)File.WriteAllText(Path.Combine(MoviesPath,name),name);
  File.WriteAllText(Path.Combine(MoviesPath,"legalsplash-xbox.bk2"),"untouched");
  using(var app=new Manager()){
   Check(app.splash.CheckState==CheckState.Unchecked&&app.splash.Enabled,"initial unchecked");
   SetSplash(MoviesPath,true);app.RefreshSplash();Check(app.splash.CheckState==CheckState.Checked&&SplashNames.All(n=>File.ReadAllText(Path.Combine(MoviesPath,n+".bak"))==n),"disable three preserve bytes");
   SetSplash(MoviesPath,false);app.RefreshSplash();Check(app.splash.CheckState==CheckState.Unchecked&&SplashNames.All(n=>File.ReadAllText(Path.Combine(MoviesPath,n))==n),"restore three preserve bytes");
   File.Move(Path.Combine(MoviesPath,SplashNames[0]),Path.Combine(MoviesPath,SplashNames[0]+".bak"));app.RefreshSplash();
   Check(app.splash.CheckState==CheckState.Indeterminate&&app.splash.Enabled,"mixed state");
   SetSplash(MoviesPath,true);app.RefreshSplash();Check(app.splash.CheckState==CheckState.Checked,"resolve mixed");
   File.WriteAllText(Path.Combine(MoviesPath,SplashNames[0]),"duplicate");app.RefreshSplash();Check(!app.splash.Enabled,"duplicate disabled");
   bool rejected=false;try{SetSplash(MoviesPath,false);}catch(IOException){rejected=true;}
   Check(rejected&&File.ReadAllText(Path.Combine(MoviesPath,SplashNames[0]))=="duplicate"&&SplashNames.All(n=>File.Exists(Path.Combine(MoviesPath,n+".bak"))),"duplicate untouched");
   File.Delete(Path.Combine(MoviesPath,SplashNames[0]));SetSplash(MoviesPath,false);
   File.Delete(Path.Combine(MoviesPath,SplashNames[0]));app.RefreshSplash();Check(!app.splash.Enabled,"missing disabled");
   File.WriteAllText(Path.Combine(MoviesPath,SplashNames[0]),SplashNames[0]);
   using(var locked=File.Open(Path.Combine(MoviesPath,SplashNames[1]),FileMode.Open,FileAccess.Read,FileShare.None)){
    rejected=false;try{SetSplash(MoviesPath,true);}catch(IOException){rejected=true;}
    Check(rejected&&ReadSplash(MoviesPath)==SplashState.Enabled,"rollback after locked second file");
   }
   Check(File.ReadAllText(Path.Combine(MoviesPath,"legalsplash-xbox.bk2"))=="untouched","unrelated movie untouched");
   app.RefreshSplash();Check(app.splash.Bounds.Bottom<app.Controls.OfType<Button>().First(b=>b.Text=="Reload").Top,"splash layout");
   app.CreateControl();using(var bitmap=new Bitmap(app.Width,app.Height)){app.DrawToBitmap(bitmap,new Rectangle(0,0,bitmap.Width,bitmap.Height));bitmap.Save(Path.Combine(path,"portable-ui.png"));}
  }
  var actual=FindGames(SteamRoots());Check(actual.Count>0,"real Steam discovery");
  File.WriteAllText(Path.Combine(path,"PASS.txt"),"Modern and legacy Steam library detection; custom install name; saved location; derived Workshop paths; checkbox state; disable/restore; mixed; duplicate; missing; rollback on locked file; unrelated movie preserved; layout; live Steam discovery passed.\r\n"+String.Join("\r\n",actual));
 }
 static void Test(string path){
  test=true;data=Path.Combine(path,"Settings");string src=file;
  Directory.CreateDirectory(path);file=Path.Combine(path,"modlist.json");
  File.Copy(src,file);File.Copy(src+".org",file+".org");string backup=File.ReadAllText(file+".org");
  using(var app=new Manager()){
   var handle=app.list.Handle;Application.DoEvents();using(var img=new Bitmap(app.list.Width,app.list.Height)){app.list.DrawToBitmap(img,app.list.ClientRectangle);img.Save(Path.Combine(path,"list.png"));}
   var liveIds=Mods(Read(src)).Keys.OrderBy(id=>id).ToArray();
   Check(app.list.Items.Count==app.mods.Count&&app.mods.Where(m=>!m.discovered).Select(m=>m.id).OrderBy(id=>id).SequenceEqual(liveIds)&&app.mods.All(m=>m.state=="Installed")&&app.mods.Where(m=>m.discovered).All(m=>!m.on),"inventory");
   Func<Mod[]> displayed=()=>app.list.Items.Cast<ListViewItem>().Select(item=>(Mod)item.Tag).ToArray();
   var active=displayed().Where(m=>m.on).ToArray();
   var hits=app.Matches(false);
   Check(!app.mods.Any(m=>!m.on&&m.content.Count>0),"defer disabled work");
   var duplicate=new Mod("comparison-copy",(J)Mods(Read(file))["3501217348"]);
   var originalIndex=app.index;
   var pilot=app.mods.First(m=>m.id=="3501217348");
   string checkPath=hits.First(h=>h.path.Contains("MechSelectListItem")).path;
   app.index=new Dictionary<string,List<Mod>>{{checkPath,new List<Mod>{pilot,duplicate}}};
   Check(app.Matches(false).Single().comparison=="Identical","same PAK comparison");
   app.index=originalIndex;
   var timer=Stopwatch.StartNew();var preview=app.Matches(true);timer.Stop();
   File.WriteAllText(Path.Combine(path,"timing.txt"),"Preview ms "+timer.ElapsedMilliseconds);
   File.WriteAllLines(Path.Combine(path,"Results.txt"),preview.Select(h=>h.path+" "+h.comparison+" "+h.evidence));
   Check(hits.Any(h=>h.path.Contains("MechSelectListItem")&&h.rank==1&&h.Result.Contains("PilotOverhaul")&&h.comparison=="Different")&&preview.Any(h=>h.path.Contains("KeybindingOptionsWidget")&&h.Result.Contains("Mod Options")&&h.comparison=="Different"),"asset comparison "+String.Join(",",preview.Take(1).Select(h=>h.path+" "+h.comparison+" "+h.evidence)));
   Check(app.mods.All(m=>m.pakOK),"PAK coverage "+String.Join(",",app.mods.Where(m=>!m.pakOK).Select(m=>m.name)));
   var yaml=app.mods.First(m=>m.name=="Yet Another Mechlab");
   var refs=NameComparison(hits.First(h=>h.path.Contains("MechSelectListItem")));
   Check(refs.Contains("MechAffinityText")&&refs.Contains("GetCurrentMechTonnage"),"name comparison");
   Check(ModList.StatusSymbol(yaml)=="conflict","red conflict symbol");
   var clean=app.mods.First(m=>m.on&&m.shared==0&&m.pakOK);Check(ModList.StatusSymbol(clean)=="check","clean green check");
   var off=app.mods.First(m=>!m.on);Check(ModList.StatusSymbol(off)=="-","disabled dash");
   var unknown=new Mod("unknown-fixture",new J{{"bEnabled",true},{"cachedPakPaths",new[]{"unavailable"}}}){state="Installed"};Check(ModList.StatusSymbol(unknown)=="?","unknown symbol");
   var smallScreen=new Rectangle(200,100,900,600);
   var shortTip=LayoutTip("Short mod description.",app.Font,smallScreen);
   var longTip=LayoutTip(String.Join("\r\n",Enumerable.Repeat("Long developer notes with a very long path "+new string('x',900)+" and extra text.",100)),app.Font,smallScreen);
   Check(!shortTip.clipped&&longTip.clipped&&longTip.text.Contains("Mod details")&&longTip.size.Width<=560&&longTip.size.Height<=420,"hover constrained and full details available");
   var placement=TipPosition(new Point(smallScreen.Right-2,smallScreen.Bottom-3),smallScreen,longTip.size);
   Check(smallScreen.Contains(new Rectangle(placement,longTip.size)),"hover fits near screen corner");
   Check(app.hover.OwnerDraw&&ModList.RowBackground(true)!=ModList.RowBackground(false),"themed hover and selected row");
   string releaseFixture="[{\"tag_name\":\"v9.0.0\",\"draft\":true},{\"tag_name\":\"v0.10.0\",\"draft\":false,\"prerelease\":true},{\"tag_name\":\"v0.4.1\",\"draft\":false},{\"tag_name\":\"v999.0.0-evil\",\"draft\":false}]";
   Check(LatestVersion(releaseFixture)==new Version("0.10.0")&&LatestVersion("[]")==null,"numeric release version, beta releases included, drafts and invalid tags ignored");
   Check(app.updateButton.Right<=app.ClientSize.Width&&app.updateButton.Left>app.location.Right,"update control layout");
   var lampRect=yaml.row.SubItems[5].Bounds;
   Check(yaml.light==Color.FromArgb(255,85,88)&&app.list.LightAt(new Point(lampRect.Right-18,lampRect.Top+lampRect.Height/2))==yaml,"red lamp target");
   Check(app.list.LightAt(new Point(lampRect.Left+12,lampRect.Top+lampRect.Height/2))==null,"number click");
   app.list.OpenOverlaps(yaml);
   app.list.OpenOverlaps(pilot);
   Check(app.OverlapTip(yaml).Contains("PilotOverhaul")&&app.OverlapTip(yaml).Contains("MechSelectListItem"),"tooltip");
   app.ShowAssets(null);
   Check(Rating("/Game/Textures/T_Banner.uasset").rank==0&&Rating("/Game/Blueprints/BP_Travel.uasset").rank==2&&Rating("/Game/Other.uasset").rank==1,"severity");
   var before=app.index;
   Mod a=new Mod("a",new J{{"bEnabled",true},{"cachedPakPaths",new[]{"a"}}}){state="Installed",order=2};
   Mod b=new Mod("b",new J{{"bEnabled",false},{"cachedPakPaths",new[]{"b"}}}){state="Installed",order=2};
   a.Manifest(new[]{"/Game/A.uasset","/game/A.uasset"});b.Manifest(new[]{@"\game\a.uasset"});
   app.index=IndexAssets(new[]{a,b});Check(app.Matches(false).Count==0&&app.Matches(true).Single().Result.Contains("Tied"),"preview and deduplication");
   b.on=true;b.order=3;Check(app.Matches(false).Single().Result=="b (3)","priority preview");b.order=null;Check(app.Matches(false).Single().Result=="Unknown order","unknown priority");
   Check(app.Matches(false).Single().comparison=="Unknown","unavailable data");
   app.Render();Check(a.light==Color.White,"unknown light");
   var key="/Game/A.uasset";var pa=new Parts();var pb=new Parts();a.content[key]=pa;b.content[key]=pb;
   pa.Add(".uasset","aa");pb.Add(".uasset","aa");pa.Add(".uexp","bb");pb.Add(".uexp","bb");
   Check(app.Matches(false).Single().comparison=="Identical"&&app.Matches(false).Single().Level=="None","identical payload");
   a.shared=b.shared=0;app.Render();Check(a.light==Color.FromArgb(60,222,142),"identical light");
   pb.digests[".uexp"]="cc";Check(app.Matches(false).Single().comparison=="Different","different companion");
   pb.digests[".uexp"]=null;Check(app.Matches(false).Single().comparison=="Unknown","unreadable companion");
   pb.digests.Remove(".uexp");Check(app.Matches(false).Single().comparison=="Different","missing companion");
   app.index=before;app.Render();
   Check(displayed().Take(active.Length).All(m=>m.on)&&active.All(m=>m.order.HasValue),"enabled first");
   Check(active.Select(m=>m.order).SequenceEqual(active.Select(m=>m.order).OrderBy(n=>n))&&active.First().order==0&&active.Last().order==99,"numeric order filter=["+app.filter.Text+"] count="+app.list.Items.Count+" mod="+app.mods.Count+" "+String.Join(", ",displayed().Select(m=>m.name+"="+m.order+" "+m.on)));
   Check(active.Where(m=>m.order==99).Select(m=>m.name).SequenceEqual(new[]{"vonBiomes","vonHUD"}),"tie order");
   app.ToggleOrder();Check(displayed().First().order==99&&!app.dirty,"reverse");app.ToggleOrder();
   Check(!app.dirty&&File.ReadAllText(file)==app.original,"display only");
   var side=app.mods.First(m=>m.name=="SideHustle");bool initial=side.on;
   app.profiles.Text="Baseline";app.SaveProfile();
   string transfer=Path.Combine(path,"Roundtrip.mw5profile.json");
   string originalConfig=File.ReadAllText(file);
   Write(transfer,app.ProfileJson());var shared=ReadProfile(transfer);
   Check(shared.enabled.Count==app.mods.Count&&shared.priorities.Count==app.mods.Count(m=>m.order.HasValue)&&shared.metadata.Count==app.mods.Count,"export full configuration and metadata");
   Check(!File.ReadAllText(transfer).Contains("cachedPakPaths")&&!File.ReadAllText(transfer).Contains("C:\\\\"),"portable profile without local paths");
   app.StageProfile(shared);Check(!app.dirty,"round trip identical");
   shared.enabled[side.id]=!initial;shared.priorities[side.id]=side.order.Value+1;
   shared.enabled["9999999999"]=true;shared.metadata["9999999999"]=new J{{"name","Missing test mod"}};
   Check(app.ProfilePreview(shared).Contains("Missing test mod")&&app.ProfilePreview(shared).Contains("1 not listed locally"),"missing preview");
   app.StoreImportedProfile(shared,app.UniqueImportedName("Roundtrip.mw5profile"));
   Check(app.profiles.Text=="Roundtrip"&&File.Exists(Path.Combine(app.Presets,"Roundtrip.json"))&&app.UniqueImportedName("Roundtrip")=="Roundtrip (2)","imported named profile and duplicate protection");
   Check(app.dirty&&side.on!=initial&&side.order==side.originalOrder+1&&File.ReadAllText(file)==originalConfig,"import stages without writing game config");
   Check(ReadProfile(Path.Combine(app.Presets,"Roundtrip.json")).enabled.ContainsKey("9999999999"),"missing mod retained in imported profile");
   foreach(string invalid in new[]{"{}","{\"enabled\":{\"x\":1}}","{\"enabled\":{\"x\":true},\"priorities\":{\"x\":\"oops\"}}","{\"format\":\"MW5Manager.Profile\",\"schemaVersion\":2,\"gameId\":784080,\"enabled\":{\"x\":true}}"}){
    bool rejected=false;try{DecodeProfile(invalid);}catch{rejected=true;}Check(rejected,"reject invalid import");
   }
   Check((bool)DecodeProfile("{\"x\":true}").enabled["x"],"legacy profile");
   app.profiles.Text="Baseline";app.LoadProfile();Check(!app.dirty&&side.on==initial&&side.order==side.originalOrder,"restore after import");
   var toolbar=app.Controls.OfType<Button>().Where(x=>x.Top==64).OrderBy(x=>x.Left).ToArray();
   Check(toolbar.Length==5&&toolbar.Zip(toolbar.Skip(1),(a1,b1)=>a1.Right<=b1.Left).All(x=>x)&&toolbar.Last().Right<=app.ClientSize.Width,"profile toolbar fits");
   foreach(int d in new[]{1,-1}){
    side.row.EnsureVisible();var r=side.row.SubItems[1].Bounds;Mod picked;
    var point=new Point(d<0?r.Left+10:r.Right-10,r.Top+r.Height/2);
    Check(app.list.Direction(point,out picked)==d&&picked==side,"hit "+d+" "+r);
    app.list.Adjust(picked,d);
    Check(side.on==initial&&side.order==side.originalOrder+(d==1?1:0)&&app.dirty==(d==1),"inline change");
   }
   app.Priorities(false);Check(app.dirty&&app.mods.Where(m=>!m.on).All(m=>m.order==m.originalOrder),"disabled unchanged");
   app.Save(false);Check(app.mods.Where(m=>m.on).Select(m=>m.order).Distinct().Count()==active.Length,"unique saved");
   app.Priorities(true);Check(app.mods.All(m=>m.order==m.authorOrder),"defaults");
   app.RefreshFile();app.LoadProfile();app.Save(false);
   Check(json.Serialize(Read(src))==json.Serialize(Read(file)),"priority restore");
   side=app.mods.First(m=>m.name=="SideHustle");app.filter.Text="SideHustle";
   Check(app.list.Items.Count==1,"search");
   side.row.Checked=!initial;Application.DoEvents();Check(app.dirty,"checkbox");
   app.Save(true);Check((bool)((J)Mods(Read(file))[side.id])["bEnabled"]!=initial,"toggle");
   app.LoadProfile();app.Save(false);
   Check(json.Serialize(Read(src))==json.Serialize(Read(file)),"restore");
   Check(File.ReadAllText(file+".org")==backup,"backup");
   string report=app.Report();Check(report.Contains("70 frames")&&!report.Contains("Report unavailable"),"crash history");
   File.AppendAllText(file," ");bool blocked=false;try{app.Save(false);}catch(Exception e){blocked=e.Message.Contains("changed on disk");}
   Check(blocked,"external change");File.WriteAllText(file,backup);app.RefreshFile();
   var retained=Mods(Read(file)).Where(k=>((System.Collections.IEnumerable)((J)k.Value)["cachedPakPaths"]).Cast<string>().All(File.Exists)).Select(k=>k.Key).OrderBy(id=>id).ToArray();
   Check(app.mods.Count(m=>m.state=="Missing")==app.mods.Count(m=>!m.discovered)-retained.Length,"orphan detection");
   foreach(var m in app.mods.Where(m=>m.state=="Missing"))m.remove=true;
   app.Render();app.Save(false);Check(app.mods.Where(m=>!m.discovered).Select(m=>m.id).OrderBy(id=>id).SequenceEqual(retained),"prune");
   const string newId="3182443043";
   var local=Read(file);Mods(local).Remove(newId);Write(file,json.Serialize(local));app.filter.Clear();app.RefreshFile();
   var newMod=app.mods.Single(m=>m.id==newId);string initialFile=File.ReadAllText(file);
   Check(newMod.discovered&&!newMod.on&&newMod.state=="Installed"&&newMod.name=="Delayed Deadlines"&&!app.dirty&&newMod.row.SubItems[3].Text=="New download","discover real Workshop mod without enabling");
   app.Save(false);Check(File.ReadAllText(file)==initialFile,"unchecked new downloads not registered");
   newMod.row.Checked=true;Application.DoEvents();Check(app.dirty&&newMod.row.SubItems[3].Text=="New - pending"&&File.ReadAllText(file)==initialFile,"new download staged by checkbox");
   app.Save(false);var added=Mods(Read(file));var registered=(J)added[newId];
   Check((bool)registered["bEnabled"]&&Convert.ToDecimal(registered["defaultLoadOrder"])==newMod.authorOrder&&((System.Collections.IEnumerable)registered["cachedPakPaths"]).Cast<string>().All(File.Exists),"new mod registered with valid PAK paths and default priority");
   Check(added.Count==Mods(json.Deserialize<J>(initialFile)).Count+1&&Mods(json.Deserialize<J>(initialFile)).All(k=>json.Serialize(k.Value)==json.Serialize(added[k.Key])),"registration preserves all existing mod entries");
   Check(app.mods.Count(m=>m.id==newId)==1&&app.mods.Single(m=>m.id==newId).on&&!app.mods.Single(m=>m.id==newId).discovered&&!app.dirty,"registered mod reload no duplicates");
   var incomplete=Path.Combine(path,"incomplete");Directory.CreateDirectory(incomplete);bool incompleteRejected=false;try{WorkshopEntry(incomplete);}catch{incompleteRejected=true;}Check(incompleteRejected,"incomplete Workshop download rejected");
   File.WriteAllText(Path.Combine(path,"PASS.txt"),"Workshop discovery, disabled-by-default, staged registration, valid PAK paths, preservation of existing entries, reload deduplication, incomplete download rejection, profile export/import, named profile collision protection, missing mods, legacy compatibility, invalid input, staged-only import, toolbar layout, green checks, red conflict indicators, unknown and disabled symbols, unified row highlight, screen-bounded wrapped dark hover, filtered details, name comparison, inline controls, hover details, PAK coverage, asset view, priorities, severity, disabled preview, deduplication, filters, manual +/-1, unique numbering, defaults, priority restore, ascending numeric order, ties, disabled last, reverse sorting, inventory, UI toggle, search, save, profiles, backup, crash report, concurrent change, cleanup passed.\r\n"+report.Substring(0,Math.Min(report.Length,380)));
  }
 }
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  try{
   if(args.Length==2&&args[0]=="release-probe"){var result=ReadRelease();File.WriteAllText(args[1],result.latest==null?result.error:result.latest.ToString());return 0;}
   if(args.Length==2&&args[0]=="portable-test"){PortableTest(args[1]);return 0;}
   if(!ResolveGame(args.Length==0))return 1;
   if(args.Length==2&&args[0]=="test"){Test(args[1]);return 0;}
   if(args.Length==1&&args[0]=="shortcut"){Link();return 0;}
   using(var app=new Manager()){
    string marker=Path.Combine(data,"ShortcutCreated.txt");
    if(!File.Exists(marker))try{Write(marker,Link());}catch(Exception e){app.status.Text="Desktop shortcut unavailable. "+e.Message;}
    Application.Run(app);
   }
   return 0;
  }catch(Exception e){
   if(args.Length>0)File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"diagnostic.txt"),e.ToString());
   else MessageBox.Show(e.Message,"MW5 Mod Manager");return 1;
  }
 }
}















