using System.Xml;
using System.Xml.Linq;
using System.Text.RegularExpressions;
namespace Faktur;

public record Identity(string Type,string Number)
{
    public string Digits => Regex.Replace(Number,@"[.\s-]","");
    public bool Valid => Regex.IsMatch(Digits,Type switch {
        "NPWP"=> "^[0-9]{15,16}$", "National ID"=>"^[0-9]{16}$", _=>"(?!)"});
    public override string ToString()=> $"{Type}  {Number}";
}
public record Candidate(string Name,string Tax,string Nik,bool UnsafeTax=false,bool UnsafeNik=false)
{
    public Identity? Preferred => Tax!="" ? new("NPWP",Tax) : Nik!="" ? new("National ID",Nik) : null;
    public bool Reliable => Tax!="" ? !UnsafeTax : !UnsafeNik;
    public override string ToString()=> $"{Name}  •  NPWP {Tax}  •  KTP {Nik}" + (Reliable?"":"  ⚠ sel numerik");
}
public class Row
{
    internal XElement Node;
    public Book Source;
    public int No {get;}
    public int Start {get;}
    public int End {get;}
    public string FileName=>Path.GetFileName(Source.PathName);
    public string Get(string name)=>Node.Element(Node.Name.Namespace+name)?.Value??"";
    public string Ref=>Get("RefDesc");
    public string Code=>Ref.Split('-')[0].Trim();
    public string Invoice=>Ref.Split('-').ElementAtOrDefault(1)?.Trim()??"";
    public string Name=>Get("BuyerName");
    public Identity Original=>new(Get("BuyerDocument"),Get("BuyerDocumentNumber"));
    public Identity? Change {get;private set;}
    public Identity Result=>Change??Original;
    public List<Candidate> Choices=[];
    public string Master=>string.Join(" | ",Choices);
    public string Status {get;private set;}="Valid";
    public string Notes {get;private set;}="";
    public bool Duplicate;
    public bool Removed {get;private set;}
    public bool Pending=>Status is "Periksa" or "Konflik" or "Tidak ditemukan" or "Kosong";
    public Row(Book source,XElement node,int i,int end){
        Source=source;Node=node;No=i;Start=((IXmlLineInfo)node).LineNumber;End=end;
    }
    public bool QuoteFix => Original.Type=="National ID" &&
        Regex.IsMatch(Original.Number,@"^'[0-9]{16}\z") && Change==null && !Removed;
    public bool IsTin => Original.Type=="TIN";
    public void Reset(){
        Change=null;Removed=false;
        var missing=new[]{"TaxInvoiceDate","RefDesc","BuyerDocument","BuyerDocumentNumber","BuyerName"}
            .Where(k=>!(IsTin && k=="BuyerDocumentNumber") && string.IsNullOrWhiteSpace(Get(k))).ToArray();
        Notes=missing.Length>0?"Kosong/hilang: "+string.Join(", ",missing):"";
        if(Duplicate) Notes+=" • RefDesc ganda";
        var parts=Ref.Split('-',4);
        bool malformed = parts.Length<4 || parts.Any(string.IsNullOrWhiteSpace);
        if(malformed) Notes+=" • Format RefDesc tidak lengkap";
        if(IsTin){
            if(!Regex.IsMatch(Get("BuyerTin"),@"^[0-9]{16}\z") ||
               !Regex.IsMatch(Get("BuyerIDTKU"),@"^[0-9]{22}\z"))
                Notes+=" • Periksa format BuyerTin dan BuyerIDTKU";
        }else if(QuoteFix) Notes+=" • Kutip di awal NIK";
        else if(!Original.Valid) Notes+=Original.Type=="National ID"
            ? $" • NIK harus 16 digit, ditemukan {Original.Digits.Length} karakter"
            : " • Cek identitas asli";
        Status=Notes==""?"Valid":"Periksa";
        if(Source.Index==null)return;
        Choices=Source.Index.GetValueOrDefault((Code,Invoice))??[];
        if(Choices.Count==0){Status="Tidak ditemukan";return;}
        if(Choices.Select(c=>(c.Tax,c.Nik,c.Name,c.UnsafeTax,c.UnsafeNik)).Distinct().Count()>1){
            Status="Konflik";return;
        }
        var c=Choices[0];
        if(c.Preferred is not Identity id){Status="Kosong";return;}
        if(!id.Valid||!c.Reliable||Duplicate||missing.Length>0){
            Status="Periksa";Notes+=" • Periksa master / struktur";return;
        }
        if(IsTin || malformed || QuoteFix){
            Status="Periksa";Notes+=" • Bandingkan dengan master sebelum mengubah";return;
        }
        Apply(id,"Cocok");
    }
    public void FixQuote(){
        if(!QuoteFix)throw new InvalidDataException("Koreksi kutip tidak tersedia.");
        Change=new(Original.Type,Original.Number[1..]); Status="Diedit";
        Notes="Kutip awal dihapus, kolom lain tetap";
        if(Duplicate || Ref.Split('-',4).Length<4 || Ref.Split('-',4).Any(string.IsNullOrWhiteSpace) || string.IsNullOrWhiteSpace(Name) || string.IsNullOrWhiteSpace(Get("TaxInvoiceDate"))){
            Status="Periksa";Notes+=" • Periksa struktur atau duplikat";
        }
    }
    public void Apply(Identity id,string status="Diedit"){
        if(!id.Valid)throw new InvalidDataException("Cek NPWP (15–16 digit) atau NIK (16 digit).");
        Change=new(id.Type,id.Digits);Status=status;Removed=false;
    }
    public void Keep(bool approved){
        Change=null;Removed=false;Status=approved?"Disetujui":"Dilewati";
    }
    public void Remove(){
        if(!Duplicate||!Source.Rows.Any(r=>r!=this&&r.Ref==Ref&&!r.Removed))
            throw new InvalidOperationException("Minimal satu faktur per RefDesc harus tersisa.");
        Removed=true;Status="Dikeluarkan";
    }
    public XElement Render(){
        var copy=new XElement(Node);
        if(Change is Identity id){
            var ns=copy.Name.Namespace;
            copy.SetElementValue(ns+"BuyerDocument",id.Type);
            copy.SetElementValue(ns+"BuyerDocumentNumber",id.Number);
            if(Original.Type=="National ID" && id.Type=="National ID")return copy;
            var tin=copy.Element(ns+"BuyerTin");
            if(id.Type!="NPWP")tin?.Remove();
            else if(tin!=null)tin.Value=id.Number;
            else copy.Element(ns+"BuyerDocument")!.AddBeforeSelf(new XElement(ns+"BuyerTin",id.Number));
        }
        return copy;
    }
}
public class Book
{
    public string PathName;
    public List<Row> Rows=[];
    internal Dictionary<(string,string),List<Candidate>>? Index;
    readonly XDocument doc;
    static XElement List(XDocument d)=>d.Root!.Element(d.Root.Name.Namespace+"ListOfTaxInvoice")
        ?? throw new InvalidDataException("ListOfTaxInvoice tidak ditemukan.");
    public Book(string path,Dictionary<(string,string),List<Candidate>>? master=null){
        PathName=path;Index=master;
        using var reader=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null});
        doc=XDocument.Load(reader,LoadOptions.SetLineInfo|LoadOptions.PreserveWhitespace);
        var list=List(doc);
        if(doc.Root!.Name.LocalName!="TaxInvoiceBulk"||doc.Root.Elements(list.Name).Count()!=1||
           list.Elements().Any(x=>x.Name!=list.Name.Namespace+"TaxInvoice")||!list.HasElements)
            throw new InvalidDataException("Struktur XML tidak didukung atau daftar faktur kosong.");
        foreach(var x in list.Elements()){
            using var sub=x.CreateReader();
            int end=0;
            while(sub.Read())end=((IXmlLineInfo)sub).LineNumber;
            Rows.Add(new(this,x,Rows.Count+1,end));
        }
        foreach(var group in Rows.Where(x=>x.Ref.Trim()!="").GroupBy(x=>x.Ref).Where(g=>g.Count()>1))
            foreach(var r in group)r.Duplicate=true;
        foreach(var r in Rows)r.Reset();
    }
    XDocument Shell(){
        var d=new XDocument(doc); List(d).RemoveNodes();return d;
    }
    public void Write(IEnumerable<Row> chosen,string path){
        var rows=chosen.Where(r=>!r.Removed).ToList();
        if(rows.Count==0)throw new InvalidDataException("Tidak ada faktur untuk disimpan.");
        var d=Shell();
        foreach(var b in rows.Select(r=>r.Source).Distinct())
            if(b!=this&&!XNode.DeepEquals(d.Root,b.Shell().Root))
                throw new InvalidDataException("Header berbeda. Periksa identitas penjual dan format XML sebelum menggabungkan.");
        List(d).Add(rows.Select(r=>r.Render()));
        d.Save(path,SaveOptions.DisableFormatting);
    }
    public static IEnumerable<object> Compare(Book first,Book second){
        foreach(var group in first.Rows.Concat(second.Rows).GroupBy(r=>r.Ref)){
            var a=group.Where(x=>x.Source==first).ToArray();
            var b=group.Where(x=>x.Source==second).ToArray();
            for(int i=0;i<Math.Max(a.Length,b.Length);i++){
                var x=a.ElementAtOrDefault(i);var y=b.ElementAtOrDefault(i);
                var state=x==null?"Baru":y==null?"Hilang":XNode.DeepEquals(x.Node,y.Node)?"Sama":"Berubah";
                yield return new{RefDesc=group.Key,Urutan=i+1,Status=state,Sebelum=x?.Original,Sesudah=y?.Original,
                    XML_A=x?.Node.ToString(SaveOptions.DisableFormatting),XML_B=y?.Node.ToString(SaveOptions.DisableFormatting)};
            }
        }
    }
}
