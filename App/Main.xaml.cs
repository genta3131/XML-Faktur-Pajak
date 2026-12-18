using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Text.Json;
using System.Diagnostics;
using Microsoft.Win32;
using Faktur;

namespace Desktop;
public record Log(DateTime Waktu,string Input,string Proses,int Total,int Berhasil,int Bermasalah,string Output,string Status);
public class Preferences {
    public bool Dark {get;set;}
    public bool History {get;set;}=true;
    public string Folder {get;set;}="";
    public List<Log> Entries {get;set;}=[];
}

public partial class Workspace:Window
{
    [STAThread] public static void Main()=>new Application().Run(new Workspace());
    readonly string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FakturToolkit4","settings.json");
    Preferences prefs=new();
    string[] pages=["Beranda","Periksa & perbaiki","Cocokkan Excel","Konversi Excel","Takeout Invoice","Gabung XML","Pisah XML","Bandingkan XML","Hapus Duplikat","XML Viewer","Riwayat","Pengaturan","Alat tambahan"];
    string[] tips=["Pilih alat untuk mulai. Semua data diproses di komputer ini.",
        "Buka satu atau beberapa XML. Masukkan nomor baris bila perlu. Klik dua kali untuk meninjau.",
        "Buka XML lalu pilih master XLS atau XLSX. Periksa hasil sebelum menyimpan.",
        "Setiap XML menghasilkan satu workbook berisi Ringkasan dan Detail Barang.",
        "Masukkan nomor invoice dipisahkan koma, spasi atau titik koma. Semua faktur dengan nomor tersebut ikut dipilih.",
        "Pilih beberapa XML sekaligus. Urutan mengikuti daftar file. Header harus sama.",
        "Tentukan jumlah maksimum faktur per file. Pilih folder tujuan saat menyimpan.",
        "Pilih file awal lalu file pembanding. Pasangan berdasarkan RefDesc dan urutan kemunculan. Klik dua kali untuk melihat XML.",
        "Pilih baris dengan RefDesc ganda lalu keluarkan dari hasil. Satu faktur per RefDesc harus tersisa.",
        "Cari faktur, lalu klik dua kali untuk melihat struktur XML dan rincian barang.",
        "Aktivitas 30 hari terakhir. Klik dua kali untuk membuka folder hasil.",
        "Pengaturan berlaku untuk akun Windows ini.","Pilih tindakan untuk file XML."];
    readonly int[] navPages=[0,1,2,4,12,10,11];
    bool Shared(int p)=>p is 1 or 2 or 4 or 8 or 9;
    int page;bool busy,dirty;
    List<Book> books=[];List<Row> rows=[];List<object> comparison=[];
    HashSet<Row>? subset;
    string? master,last;
    TextBox input=new();
    static SolidColorBrush Paint(string hex)=>new((Color)ColorConverter.ConvertFromString(hex));
    Button Add(System.Windows.Controls.Panel panel,string name,Func<Task> action,bool primary=false){
        var b=new Button{Content=name};
        if(primary){b.Background=Paint("#235FCC");b.Foreground=Brushes.White;}
        b.Click+=async (_,_)=>await Guard(action);panel.Children.Add(b);return b;
    }
    void Click(System.Windows.Controls.Panel panel,string name,Action action,bool primary=false)=>
        Add(panel,name,()=>{action();return Task.CompletedTask;},primary);
    void Label(string text,int size=15){
        Panel.Children.Add(new TextBlock{Text=text,FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new(0,5,0,12)});
    }
    bool Ask(string msg)=>MessageBox.Show(this,msg,"Faktur",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;
    bool Discard()=>!dirty||Ask("Tutup hasil yang belum disimpan? File asli tetap utuh.");
    async Task Guard(Func<Task> action){
        if(busy)return;
        try{await action();}
        catch(Exception e){Notice.Text=e.Message;MessageBox.Show(this,e.Message,"Proses terhenti",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
    async Task Run(Action action,string note){
        busy=true;IsEnabled=false;Notice.Text=note;Progress.Value=0;Progress.IsIndeterminate=true;
        try{await Task.Run(action);}
        finally{busy=false;IsEnabled=true;Progress.IsIndeterminate=false;}
    }
    void Persist(){
        prefs.Entries.RemoveAll(r=>r.Waktu<DateTime.Now.AddDays(-30)||!prefs.History);
        Directory.CreateDirectory(Path.GetDirectoryName(config)!);
        File.WriteAllText(config+".new",JsonSerializer.Serialize(prefs));File.Move(config+".new",config,true);
    }
    void Colors(){
        var c=prefs.Dark?new[]{"#111B2C","#E8F0FC","#1B2A40","#B0C5E2","#294363"}:new[]{"#F2F5FA","#172C47","#FFFFFF","#526783","#E6EDFA"};
        int i=0;foreach(var key in new[]{"Page","Ink","Card","Muted","Soft"})Resources[key]=Paint(c[i++]);
        Theme.Content=prefs.Dark?"☀   Terang":"☾   Gelap";
    }
    public Workspace(){
        InitializeComponent();
        try{if(File.Exists(config))prefs=JsonSerializer.Deserialize<Preferences>(File.ReadAllText(config))??new();Persist();}
        catch{prefs=new();MessageBox.Show("Pengaturan lokal tidak dapat dibaca atau disimpan.");}
        Colors();Theme.Click+=async (_,_)=>await Guard(()=>{prefs.Dark=!prefs.Dark;Colors();Persist();return Task.CompletedTask;});
        Mode.ItemsSource=Finder.Modes; Mode.SelectedIndex=0;
        Click(Lookup,"Cari",Find,true);
        Click(Lookup,"Reset",ClearSearch);
        Query.TextChanged+=(_,_)=>InvalidateSearch();
        Mode.SelectionChanged+=(_,_)=>InvalidateSearch();
        foreach(int target in navPages){
            var b=Add(Nav,pages[target],()=>{Go(target);return Task.CompletedTask;});
            b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Foreground=Brushes.White;
        }
        Search.TextChanged+=(_,_)=>Refresh();Filter.SelectionChanged+=(_,_)=>Refresh();
        Table.AutoGeneratingColumn+=(_,e)=>{
            if(e.PropertyDescriptor is System.ComponentModel.PropertyDescriptor p&&p.ComponentType==typeof(Row)){
                string[] keys=["FileName","No","Start","End","Status","Invoice","Name","Original","Result","Notes","Ref","Master","Code"];
                string[] labels=["File","No","Baris awal","Akhir","Status","Invoice","Customer","Asli","Hasil","Catatan","RefDesc","Master","Kode"];
                int i=Array.IndexOf(keys,e.PropertyName);if(i<0)e.Cancel=true;else {e.Column.Header=labels[i];if(i is 1 or 3 or 11 or 12)e.Column.Visibility=Visibility.Collapsed;}
            }
        };
        Table.AutoGeneratedColumns+=(_,_)=>{
            if(Table.ItemsSource is List<Row>){
                int pos=0;foreach(var key in new[]{"Status","Invoice","Name","Original","Result","Notes","Ref","Master","FileName","No","Start","End","Code"}){
                    var column=Table.Columns.FirstOrDefault(c=>c.SortMemberPath==key);if(column!=null)column.DisplayIndex=pos++;
                }
            }
        };
        Table.MouseDoubleClick+=async (_,_)=>await Guard(()=>{Inspect();return Task.CompletedTask;});
        Drop+=async (_,e)=>{if(page is >=1 and <=9 && e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            await Guard(()=>LoadFiles(paths));};
        PreviewKeyDown+=async (_,e)=>{
            if(Keyboard.Modifiers!=ModifierKeys.Control||busy)return;
            if(e.Key==Key.Enter && Shared(page)){e.Handled=true;await Guard(()=>{Find();return Task.CompletedTask;});}
            if(e.Key==Key.F){var box=Shared(page)?Query:Search;box.Focus();box.SelectAll();e.Handled=true;}
            if(e.Key==Key.O&&page is >=1 and <=9){e.Handled=true;await Guard(Open);}
            if(e.Key==Key.S&&page is 1 or 2 or 8){e.Handled=true;await Guard(()=>Save("Revisi"));}
        };
        Closing+=(_,e)=>e.Cancel=busy||!Discard();
        Go(0);
    }
    void Go(int target){
        bool retain=Shared(page)&&Shared(target)&&books.Count>0;
        if(retain && target==4 && books.Count>1)throw new InvalidOperationException("Untuk takeout, buka satu XML saja.");
        if(!retain){
            if(!Discard())return;
            books=[];rows=[];master=null;dirty=false;
        }
        page=target;comparison=[];subset=null;last=null;
        Lookup.Visibility=Shared(page)?Visibility.Visible:Visibility.Collapsed;
        Query.Clear();Mode.SelectedIndex=0;
        Heading.Text=pages[page];Hint.Text=tips[page];Progress.Value=0;
        for(int i=0;i<Nav.Children.Count;i++)((Button)Nav.Children[i]).Background=navPages[i]==(page is 3 or 5 or 6 or 7 or 8 or 9?12:page)?Paint("#235FCC"):Brushes.Transparent;
        Actions.Children.Clear();Foot.Children.Clear();Panel.Children.Clear();input=new(){Width=215};
        Extra.Visibility=page is 0 or 11 or 12?Visibility.Visible:Visibility.Collapsed;
        Filters.Visibility=Table.Visibility=page is 0 or 11 or 12?Visibility.Collapsed:Visibility.Visible;
        Notice.Text=page is >=1 and <=9?"Tarik XML ke sini atau tekan Ctrl+O   •   Ctrl+F cari   •   Ctrl+C salin":"";
        Search.Clear();Filter.ItemsSource=new[]{"Semua","Perlu ditinjau","Duplikat","Lolos pemeriksaan","Diperbaiki","Disetujui","Dilewati","Dikeluarkan"};
        Filter.SelectedIndex=0;Filter.Visibility=page is not (1 or 2 or 4 or 8 or 9)?Visibility.Collapsed:Visibility.Visible;
        if(page==0 || page==12){
            if(page==0){
            Label("Aktivitas 30 hari",20);
            Label($"{prefs.Entries.Count} hasil tersimpan    /    {prefs.Entries.Sum(x=>x.Total)} faktur dalam hasil");
            Label("Mulai pekerjaan",20);}
            var wrap=new WrapPanel();Panel.Children.Add(wrap);
            foreach(int i in (page==0?new[]{1,2,4,12}:new[]{3,5,6,7,8,9})){
                int k=i;var b=Add(wrap,pages[k]+"   →",()=>{Go(k);return Task.CompletedTask;},i<=2);
                b.Width=201;b.Height=66;b.HorizontalContentAlignment=HorizontalAlignment.Left;
            }
            if(page==0)Label("Terakhir disimpan",18);
            if(page==0)foreach(var entry in prefs.Entries.Take(3))Label($"{entry.Waktu:g}   •   {entry.Proses}   •   {Path.GetFileName(entry.Output)}");
        }else if(page==11){
            Label("Folder awal Simpan Sebagai",18);Label(prefs.Folder==""?"Ikuti lokasi file sumber":prefs.Folder);
            Click(Panel,"Pilih folder",()=>{var f=new OpenFolderDialog();if(f.ShowDialog()==true){prefs.Folder=f.FolderName;Persist();Go(11);}});
            Click(Panel,"Gunakan lokasi sumber",()=>{prefs.Folder="";Persist();Go(11);});
            Label("Privasi",18);Label("Riwayat menyimpan nama file, lokasi output, waktu dan jumlah faktur. Menonaktifkannya menghapus riwayat.");
            Click(Panel,prefs.History?"Nonaktifkan riwayat":"Aktifkan riwayat",()=>{
                if(prefs.History&&!Ask("Hapus riwayat dan nonaktifkan pencatatan?"))return;
                prefs.History=!prefs.History;Persist();Go(11);});
        }else if(page==10){
            Click(Actions,"Hapus riwayat",()=>{if(Ask("Hapus daftar aktivitas? File hasil tetap ada.")){prefs.Entries.Clear();Persist();Refresh();}});
        }else{
            Add(Actions,page==7?"Pilih XML awal":"Buka XML",Open,true);
            if(page==7)Add(Actions,"Pilih pembanding",Compare);
            if(page==2)Add(Actions,"Pilih master Excel",Match);
            if(Shared(page)){
                Hint.Text="1. Buka XML   ›   2. Cari atau tempel daftar error   ›   3. Tinjau hasil sebelum menyimpan. Gunakan baris dari file aktif.";
                Click(Actions,"Lihat data bermasalah",()=>{ClearSearch();Filter.SelectedIndex=1;});
                if(books.Count>0)Notice.Text=string.Join(", ",books.Select(b=>Path.GetFileName(b.PathName)));
            }
            if(page==6){Actions.Children.Add(input);input.Text="500";}
            if(page is 1 or 2 or 8){
                Click(Foot,"Tinjau / Edit",Inspect);
                Click(Foot,"Perbaiki kutip",FixSelected);
                if(page==1) Add(Actions,"Cocokkan Excel",Match);
                if(page==8)Click(Foot,"Keluarkan pilihan",Remove);
                Click(Foot,"Batalkan perubahan",()=>{foreach(var r in Table.SelectedItems.OfType<Row>().ToList())r.Reset();dirty=true;Refresh();});
                Add(Foot,"Simpan XML lengkap",()=>Save("Revisi"),true);
            }
            if(page is 1 or 2 or 8)Add(Actions,"CSV baris tampil",ExportCsv);
            if(page==3)Add(Foot,"Simpan Excel",()=>Save("Rekap"),true);
            if(page==4)foreach(var kind in new[]{"Takeout","Sisa","Keduanya"})Add(Foot,kind,()=>Save(kind),kind=="Keduanya");
            if(page==5)Add(Foot,"Gabungkan",()=>Save("Gabungan"),true);
            if(page==6)Add(Foot,"Pisahkan",()=>Save("Bagian"),true);
            if(page==9)Click(Foot,"Lihat detail",Inspect);
            if(page is not (7 or 9)){
                Click(Foot,"Buka hasil",()=>Launch(last));Click(Foot,"Folder hasil",()=>Launch(Path.GetDirectoryName(last)));
            }
        }
        Refresh();
    }
    static void Launch(string? path){
        if(path==null||(!Directory.Exists(path)&&!File.Exists(path)))throw new IOException("Hasil belum tersedia.");
        Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
    }
    void Refresh(){
        if(!IsInitialized||page is 0 or 11 or 12)return;
        bool Has(string value)=>value.Contains(Search.Text.Trim(),StringComparison.OrdinalIgnoreCase);
        if(page==10)Table.ItemsSource=prefs.Entries.Where(e=>Has(e.ToString())).ToArray();
        else if(page==7&&comparison.Count>0)Table.ItemsSource=comparison.Where(e=>Has(e.ToString()!)).ToArray();
        else{
            var f=Filter.SelectedItem as string;
            Table.ItemsSource=rows.Where(r=>(subset==null||subset.Contains(r))&&
                (f==null||f=="Semua"||(f=="Perlu ditinjau"&&r.Pending)||(f=="Duplikat"&&r.Duplicate)||(f=="Lolos pemeriksaan" && r.Status is "Valid" or "Cocok" && r.Original==r.Result)||(f=="Diperbaiki" && r.Change!=null && r.Original!=r.Result)||r.Status==f)
                &&(Search.Text.Length==0||Has($"{r.Ref} {r.Name} {r.Status} {r.Original} {r.FileName} {r.Master}"))).ToList();
        }
        Count.Text=$"{Table.Items.Count} tampil  ·  {rows.Count} faktur  ·  {rows.Count(r=>r.Pending)} perlu ditinjau";
        if(page is 7 or 10)Count.Text=$"{Table.Items.Count} baris";
    }
    async Task Open(){
        var f=new OpenFileDialog{Filter="Faktur XML|*.xml",Multiselect=page is 1 or 2 or 3 or 5 or 8 or 9};
        if(f.ShowDialog()==true)await LoadFiles(f.FileNames);
    }
    async Task LoadFiles(string[] paths){
        if(paths.Any(p=>!Path.GetExtension(p).Equals(".xml",StringComparison.OrdinalIgnoreCase))||
            (paths.Length>1&&page is 4 or 6 or 7))throw new InvalidDataException("Pilih file XML sesuai menu.");
        if(!Discard())return;
        List<Book> next=[];
        await Run(()=>next=paths.Distinct(StringComparer.OrdinalIgnoreCase).Select(p=>new Book(p)).ToList(),"Membaca faktur…");
        books=next;master=null;dirty=false;last=null;comparison=[];subset=null;
        rows=books.SelectMany(b=>b.Rows).ToList();ClearSearch();Filter.SelectedIndex=page==8?2:0;
        Refresh();Notice.Text=string.Join("  •  ",paths.Select(p=>Path.GetFileName(p)));
    }
    void Require(){if(books.Count==0)throw new InvalidOperationException("Buka XML terlebih dulu.");}
    async Task Match(){
        Require();var f=new OpenFileDialog{Filter="Master Excel|*.xlsx;*.xls"};
        if(f.ShowDialog()!=true)return;
        List<Book> next=[];
        await Run(()=>{var data=Excel.Read(f.FileName);next=books.Select(b=>new Book(b.PathName,data)).ToList();},"Mencocokkan data…");
        int changes=next.SelectMany(b=>b.Rows).Count(r=>r.Change!=null && r.Original!=r.Result);
        if(!Ask($"Master akan diterapkan dari XML sumber. {changes} identitas berbeda. Koreksi sebelumnya akan diganti. Lanjutkan?"))return;
        ClearSearch();master=f.FileName;books=next;rows=books.SelectMany(b=>b.Rows).ToList();dirty=true;Refresh();
        Notice.Text=$"{Path.GetFileName(master)}   •   {rows.Count(r=>r.Change!=null)} cocok otomatis. Tinjau baris lain.";
    }
    async Task Compare(){
        Require();var f=new OpenFileDialog{Filter="XML|*.xml"};if(f.ShowDialog()!=true)return;
        await Run(()=>comparison=Book.Compare(books[0],new Book(f.FileName)).ToList(),"Membandingkan…");
        Notice.Text=Path.GetFileName(books[0].PathName)+"  →  "+f.SafeFileName;Refresh();
    }
    void InvalidateSearch(){
        subset=null;
        if(IsInitialized && Shared(page)){Refresh();Notice.Text="Tekan Cari untuk menerapkan pencarian.";}
    }
    void ClearSearch(){
        Query.Clear();subset=null;Search.Clear();Filter.SelectedIndex=0;Refresh();
    }
    void Find(){
        Require();InvalidateSearch();Search.Clear();Filter.SelectedIndex=0;
        if(string.IsNullOrWhiteSpace(Query.Text)){ClearSearch();return;}
        var result=Finder.Search(rows,Query.Text,Mode.SelectedIndex);
        if(result.Missing.Count>0 && page==4)
            throw new InvalidDataException("Takeout belum dipilih. Tidak ditemukan: "+string.Join(", ",result.Missing.Take(10)));
        subset=result.Hits;Refresh();
        Notice.Text=(result.Missing.Count>0?$"{result.Missing.Count} tidak ditemukan: {string.Join(", ",result.Missing.Take(5))} • ":"")
            +string.Join(" • ",result.Matches.Take(4));
    }
    void FixSelected(){
        var selected=Table.SelectedItems.OfType<Row>().Where(r=>r.QuoteFix).ToList();
        if(selected.Count==0)throw new InvalidOperationException("Pilih baris National ID dengan satu kutip sebelum 16 digit.");
        if(!Ask($"Hapus kutip awal dari {selected.Count} NIK pilihan? Semua digit dan BuyerTin tetap.\n"+
            string.Join("\n",selected.Take(8).Select(r=>$"{r.Invoice}   '••••{r.Original.Number[^4..]} → ••••{r.Original.Number[^4..]}"))))return;
        foreach(var row in selected)row.FixQuote();
        dirty=true;Refresh();
    }
    void Remove(){
        var chosen=Table.SelectedItems.OfType<Row>().Where(r=>!r.Removed).ToList();
        if(chosen.Count==0)return;
        if(chosen.Any(r=>!r.Duplicate||!r.Source.Rows.Any(x=>x.Ref==r.Ref&&!x.Removed&&!chosen.Contains(x))))
            throw new InvalidOperationException("Pilih duplikat saja dan sisakan satu per RefDesc di setiap file.");
        if(!Ask($"Keluarkan {chosen.Count} faktur dari hasil?"))return;
        foreach(var r in chosen)r.Remove();dirty=true;Refresh();
    }
    void Inspect(){
        if(Table.SelectedItem==null)return;
        if(Table.SelectedItem is Log l){Launch(Path.GetDirectoryName(l.Output));return;}
        var panel=new StackPanel{Margin=new(18)};
        var w=new Window{Owner=this,Width=770,Height=590,Title="Detail faktur",WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        void Info(string text)=>panel.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Margin=new(0,6,0,6)});
        void Xml(string text)=>panel.Children.Add(new TextBox{Text=text,IsReadOnly=true,Height=260,TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,FontFamily=new FontFamily("Consolas")});
        if(Table.SelectedItem is Row r){
            Info($"{r.Ref}   /   {r.Name}\nAsli: {r.Original}     →     Hasil: {r.Result}\n{r.Status}  {r.Notes}");
            if(page is 1 or 2 or 8){
                void ActionButton(string title,Action action){
                    var button=new Button{Content=title,Margin=new(0,4,0,0),Padding=new(6)};
                    button.Click+=(_,_)=>{try{action();dirty=true;w.Close();}catch(Exception ex){MessageBox.Show(w,ex.Message);}};
                    panel.Children.Add(button);
                }
                if(r.QuoteFix)ActionButton("Hapus kutip awal NIK, pertahankan 16 digit",r.FixQuote);
                if(r.IsTin)Info($"BuyerTin: {r.Get("BuyerTin")}   BuyerIDTKU: {r.Get("BuyerIDTKU")}\nPeriksa dengan Tim Pajak sebelum mengubah jenis dokumen.");
                if(r.Choices.Count>0){
                    var select=new ComboBox{ItemsSource=r.Choices,SelectedIndex=r.Choices.Count==1?0:-1};
                    Info("Pilihan master. Verifikasi nomor dari sel numerik terhadap sumber asli.");panel.Children.Add(select);
                    ActionButton("Gunakan pilihan master",()=>{
                        if(select.SelectedItem is not Candidate c||c.Preferred==null||!c.Reliable)
                            throw new InvalidDataException("Pilih data teks yang valid atau ketik ulang identitas secara manual.");
                        r.Apply(c.Preferred);});
                }
                var type=new ComboBox{ItemsSource=new[]{"NPWP","National ID"},SelectedItem=r.Result.Type,Margin=new(0,8,0,4)};
                var number=new TextBox{Text=r.Result.Number,Padding=new(4)};
                panel.Children.Add(type);panel.Children.Add(number);
                ActionButton("Terapkan edit",()=>r.Apply(new(type.Text,number.Text)));
                ActionButton("Tandai aman  •  gunakan data asli",()=>r.Keep(true));
                ActionButton("Lewati  •  gunakan data asli",()=>r.Keep(false));
                ActionButton("Batalkan perubahan",r.Reset);
            }
            Info("Pratinjau hasil");Xml(r.Render().ToString());
        }else{
            var item=Table.SelectedItem;
            foreach(var p in item.GetType().GetProperties()){Info(p.Name);if(p.Name.StartsWith("XML"))Xml(p.GetValue(item)?.ToString()??"");else Info(p.GetValue(item)?.ToString()??"");}
        }
        w.ShowDialog();Refresh();
    }
    async Task ExportCsv(){
        Require();
        var visible=Table.Items.OfType<Row>().ToArray();
        if(visible.Length==0)throw new InvalidOperationException("Tidak ada baris yang tampil.");
        var f=new SaveFileDialog{Filter="CSV|*.csv",FileName=$"{Path.GetFileNameWithoutExtension(books[0].PathName)}_Validasi_{DateTime.Today:yyyy-MM-dd}.csv"};
        if(f.ShowDialog()!=true)return;
        if(!Path.GetExtension(f.FileName).Equals(".csv",StringComparison.OrdinalIgnoreCase))throw new IOException("Gunakan ekstensi .csv.");
        static string Cell(string value){
            if(value.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@')value="'"+value;
            return ((char)34)+value.Replace("\"","\"\"")+((char)34);
        }
        await Run(()=>{
            using var writer=new StreamWriter(f.FileName,false,new System.Text.UTF8Encoding(true));
            writer.WriteLine("File,No,Baris,RefDesc,Status,Catatan");
            foreach(var r in visible)writer.WriteLine(string.Join(",",new[]{r.FileName,r.No.ToString(),r.Start.ToString(),r.Ref,r.Status,r.Notes}.Select(Cell)));
        },"Menyimpan CSV…");
        last=f.FileName;Notice.Text="CSV tersimpan  •  "+last;
    }
    async Task Save(string mode){
        Require();
        if(page==2&&master==null)throw new InvalidOperationException("Pilih master terlebih dulu.");
        if(page==5&&books.Count<2)throw new InvalidOperationException("Pilih beberapa file sekaligus.");
        if(page==4&&(subset==null||subset.Count==0))throw new InvalidOperationException("Cari faktur yang ingin dikeluarkan terlebih dulu.");
        if(page==4){
            if(rows.Any(r=>r.Removed))throw new InvalidOperationException("Simpan revisi dan buka XML hasil sebelum takeout.");
            if(subset!.Count!=Table.Items.Count)throw new InvalidOperationException("Bersihkan saringan tabel untuk meninjau seluruh hasil.");
            if(!Ask($"Konfirmasi Tim Pajak sudah diperoleh?\n{books[0].Rows.Count} faktur • Takeout {subset.Count} • Sisa {rows.Count-subset.Count}\nOutput: {mode}\nInvoice: "+
                string.Join(", ",subset.Take(10).Select(r=>r.Invoice))+(subset.Count>10?" …":"")))return;
        }
        if(page is 1 or 2 or 8 && Table.Items.Count!=rows.Count&&!Ask("Simpan seluruh faktur kecuali yang dikeluarkan, termasuk baris di luar filter?"))return;
        if(page is 1 or 2 or 4 or 8 && rows.Any(r=>r.Pending)&&!Ask($"{rows.Count(r=>r.Pending)} faktur belum ditinjau. Lanjutkan dengan nilai yang tampil di kolom Hasil?"))return;
        if(page==5&&rows.GroupBy(x=>x.Ref).Any(g=>g.Count()>1)&&!Ask("Ada RefDesc ganda. Tetap gabungkan semua?"))return;
        var jobs=new List<(string Name,Row[] Data)>();
        void Job(string kind,IEnumerable<Row> source){
            var data=source.Where(x=>!x.Removed).ToArray();
            if(data.Length==0)throw new InvalidDataException("Hasil "+kind+" kosong. Pilih jenis ekspor lain.");
            jobs.Add(($"{Path.GetFileNameWithoutExtension(data[0].FileName)}_{kind}_{DateTime.Today:yyyy-MM-dd}."+(page==3?"xlsx":"xml"),data));
        }
        if(page==4){
            if(mode!="Sisa")Job("Takeout",subset!.OrderBy(r=>r.No));
            if(mode!="Takeout")Job("Sisa",rows.Where(r=>!subset!.Contains(r)));
        }else if(page==6){
            if(!int.TryParse(input.Text,out var size)||size<1)throw new InvalidDataException("Masukkan ukuran bagian minimal 1.");
            int n=0;foreach(var part in rows.Chunk(size))Job($"Bagian_{++n:D3}",part);
        }else if(page==5)Job(mode,rows);
        else foreach(var b in books)Job(mode,b.Rows);
        string folder=Directory.Exists(prefs.Folder)?prefs.Folder:Path.GetDirectoryName(books[0].PathName)!;
        var paths=new List<string>();
        if(jobs.Count==1){
            var f=new SaveFileDialog{InitialDirectory=folder,FileName=jobs[0].Name,Filter=page==3?"Excel|*.xlsx":"XML|*.xml"};
            if(f.ShowDialog()!=true)return;
            if(!Path.GetExtension(f.FileName).Equals(page==3?".xlsx":".xml",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Ekstensi hasil tidak sesuai.");
            paths.Add(f.FileName);
        }else{
            var f=new OpenFolderDialog{InitialDirectory=folder,Title=$"Folder untuk {jobs.Count} hasil"};
            if(f.ShowDialog()!=true)return;
            foreach(var job in jobs){
                string path=Path.Combine(f.FolderName,job.Name);int n=1;
                while(File.Exists(path)||paths.Contains(path,StringComparer.OrdinalIgnoreCase))
                    path=Path.Combine(f.FolderName,Path.GetFileNameWithoutExtension(job.Name)+$"_{++n}"+Path.GetExtension(job.Name));
                paths.Add(path);
            }
        }
        if(paths.Any(p=>books.Any(b=>string.Equals(p,b.PathName,StringComparison.OrdinalIgnoreCase))||
            string.Equals(p,master,StringComparison.OrdinalIgnoreCase)))throw new IOException("Pilih nama lain. File sumber dilindungi.");
        int completed=0;last=null;
        try{
            await Run(()=>{
                foreach(var job in jobs){
                    var path=paths[completed];var data=job.Data;var tmp=path+"."+Guid.NewGuid().ToString("N")+Path.GetExtension(path);
                    try{
                        if(mode=="Rekap")Excel.Write(data,tmp);else data[0].Source.Write(data,tmp);
                        File.Move(tmp,path,jobs.Count==1);
                    }finally{if(File.Exists(tmp))File.Delete(tmp);}
                    last=path;completed++;
                    int issues=data.Count(r=>r.Pending);
                    if(prefs.History)prefs.Entries.Insert(0,new(DateTime.Now,data[0].FileName,mode,data.Length,data.Length-issues,issues,path,"Disimpan"));
                    Dispatcher.Invoke(()=>{Progress.IsIndeterminate=false;Progress.Value=completed*100.0/jobs.Count;Notice.Text=$"{completed} / {jobs.Count} selesai";});
                }
            },"Menyimpan hasil…");
        }catch(Exception ex){throw new IOException($"{completed}/{jobs.Count} tersimpan. "+ex.Message);}
        finally{if(completed>0)Persist();}
        if(page!=4 || mode=="Keduanya")dirty=false;Notice.Text=$"{completed} hasil tersimpan   •   {last}";
    }
}
