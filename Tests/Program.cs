using Faktur;
using ClosedXML.Excel;
using System.Xml.Linq;
var dir=Directory.CreateTempSubdirectory();
int tests=0;
void Check(bool ok,string message){
    if(!ok)throw new Exception(message);
    Console.WriteLine("PASS "+message);tests++;
}
string FileAt(string name)=>Path.Combine(dir.FullName,name);
try{
    string original="0012345678901234",tax="0123456789012356";
    string Item(int i)=>$"""
    <TaxInvoice>
      <TaxInvoiceDate>2026-01-01</TaxInvoiceDate><RefDesc>C-{i}-1-Test</RefDesc>
      <BuyerDocument>National ID</BuyerDocument><BuyerDocumentNumber>{original}</BuyerDocumentNumber>
      <BuyerName>Contoh &amp; Co</BuyerName><ListOfGoodService><GoodService><Name>Item</Name><Qty>2</Qty><VAT>1.23</VAT><TaxBase>10.25</TaxBase></GoodService></ListOfGoodService>
    </TaxInvoice>
    """;
    var xml=FileAt("sample.xml");var xls=FileAt("master.xlsx");
    var text="<TaxInvoiceBulk xmlns='urn:sample'><TIN>X</TIN><ListOfTaxInvoice>\n"+string.Join("\n",new[]{1,2,3,4,5,6,7,8,8}.Select(Item))+"\n</ListOfTaxInvoice></TaxInvoiceBulk>";
    File.WriteAllText(xml,text);
    using(var wb=new XLWorkbook()){
        var ws=wb.AddWorksheet("Master");
        ws.Cell("A1").InsertData(new string[][]{
            ["Custumer Code","Invoice","NPWP","KTP"],
            ["C","1",tax,original],["C","2","",tax],["C","3","123",tax],
            ["C","4","",tax],["C","4",tax,original],["C","5","",""],["C","7","",original],
            ["C","8",tax,original]});
        ws.Cell("C8").Value=123456789012345d;
        wb.SaveAs(xls);
    }
    var book=new Book(xml,Excel.Read(xls));var a=book.Rows;
    Check(a.Count==9&&a[0].Start==2&&a[0].End==6,"line ranges");
    Check(a[0].Result==new Identity("NPWP",tax),"tax priority and leading zero");
    Check(a[1].Result==new Identity("National ID",tax),"KTP fallback");
    Check(a[2].Pending&&a[2].Change==null,"invalid tax leaves original");
    Check(a[3].Status=="Konflik"&&a[3].Change==null,"master conflict");
    Check(a[4].Status=="Kosong"&&a[5].Status=="Tidak ditemukan","empty and missing master");
    Check(a[6].Pending,"numeric cell");
    Check(a[7].Duplicate&&a[7].Change==null,"duplicate manual");
    a[7].Apply(new("NPWP",tax));Check(a[8].Change==null,"separate duplicate edits");
    a[2].Keep(true);Check(a[2].Status=="Disetujui"&&a[2].Result.Number==original,"manual approval");
    a[2].Reset();Check(a[2].Pending,"undo");
    var part=FileAt("part.xml");book.Write(a.Take(2),part);
    var result=new Book(part);
    Check(result.Rows.Count==2&&result.Rows[0].Get("BuyerTin")==tax,"takeout and BuyerTin");
    Check(XDocument.Load(part).Root.Elements().First().Value=="X","header preserved");
    var rest=FileAt("rest.xml");book.Write(a.Skip(2),rest);
    Check(new Book(rest).Rows.Count==7,"remainder");
    var merged=FileAt("merged.xml");result.Write(result.Rows.Concat(new Book(rest).Rows),merged);
    Check(new Book(merged).Rows.Count==9,"merge");
    Check(Book.Compare(book,result).Count()==9,"compare");
    int n=0;foreach(var batch in a.Chunk(4))book.Write(batch,FileAt($"split{++n}.xml"));
    Check(n==3&&new Book(FileAt("split3.xml")).Rows.Count==1,"split");
    a[8].Remove();book.Write(a,merged);Check(new Book(merged).Rows.Count==8,"remove selected duplicate");
    bool refused=false;try{a[7].Remove();}catch(InvalidOperationException){refused=true;}
    Check(refused,"keep last duplicate");
    var outXls=FileAt("result.xlsx");Excel.Write(a,outXls);
    using var report=new XLWorkbook(outXls);
    Check(report.Worksheets.Count==2&&report.Worksheet(1).Cell("F2").GetString()==tax,"Excel text identifier");
    Check(report.Worksheet(1).Cell("I2").GetDouble()==10.25&&report.Worksheet(2).Cell("I2").GetDouble()==1.23,"DPP and VAT");
    Check(File.ReadAllText(xml)==text,"source intact");
    var other=FileAt("other.xml");File.WriteAllText(other,text.Replace(">X<",">Y<"));
    refused=false;try{book.Write(a.Concat(new Book(other).Rows),merged);}catch(InvalidDataException){refused=true;}
    Check(refused,"reject mixed headers");
    File.WriteAllText(other,text.Replace("\n",""));Check(new Book(other).Rows.Count==9,"single line XML");
    Console.WriteLine($"{tests} checks passed");
}finally{dir.Delete(true);}
