using ClosedXML.Excel;
using ExcelDataReader;
using System.Globalization;
using System.Text;
namespace Faktur;

public static class Excel
{
    public static Dictionary<(string,string),List<Candidate>> Read(string path){
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var stream=File.OpenRead(path);
        using var sheet=ExcelReaderFactory.CreateReader(stream);
        var data=new Dictionary<(string,string),List<Candidate>>();
        if(!sheet.Read())throw new InvalidDataException("Master kosong.");
        string Cell(int i)=>i<0?"":sheet.GetValue(i) switch{
            double v=>v.ToString("0.################",CultureInfo.InvariantCulture),
            var obj=>obj?.ToString()?.Trim()??""};
        var fields=Enumerable.Range(0,sheet.FieldCount).ToDictionary(i=>Cell(i).ToLowerInvariant()=="custumer code"?"customer code":Cell(i).ToLowerInvariant()+ (Cell(i)==""?i.ToString():""));
        int Col(string key)=>fields.GetValueOrDefault(key,-1);
        string Text(string key)=>Cell(Col(key));
        bool Numeric(string key)=>Col(key)>=0&&sheet.GetValue(Col(key)) is double or int;
        if(Col("customer code")<0||Col("invoice")<0||Col("npwp")+Col("ktp")==-2)
            throw new InvalidDataException("Sheet pertama membutuhkan Customer Code, Invoice dan NPWP atau KTP.");
        while(sheet.Read()){
            var key=(Text("customer code"),Text("invoice"));
            if(key.Item1==""||key.Item2=="")continue;
            if(!data.TryGetValue(key,out var group))data[key]=group=[];
            group.Add(new(Text("cust name")!=""?Text("cust name"):Text("foreign name"),Text("npwp"),Text("ktp"),Numeric("npwp"),Numeric("ktp")));
        }
        if(data.Count==0)throw new InvalidDataException("Tidak ada pasangan kode dan invoice.");
        return data;
    }
    public static void Write(IEnumerable<Row> rows,string path){
        using var wb=new XLWorkbook();
        var head=wb.AddWorksheet("Ringkasan");var detail=wb.AddWorksheet("Detail Barang");
        void Put(IXLWorksheet ws,int line,params object[] values){
            for(int col=0;col<values.Length;col++)
                ws.Cell(line,col+1).Value=XLCellValue.FromObject(values[col]);
        }
        Put(head,1,"No","TaxInvoiceDate","RefDesc","BuyerName","BuyerDocument","BuyerDocumentNumber","BuyerIDTKU","Jumlah Barang","Total DPP","Total PPN","Total STLG");
        Put(detail,1,"No Faktur","RefDesc","Nama Barang","Qty","Unit","Harga","Diskon","DPP","PPN");
        int n=0,line=1;
        foreach(var r in rows.Where(r=>!r.Removed)){
            n++;decimal tax=0,vat=0,stlg=0;int count=0;
            var ns=r.Node.Name.Namespace;
            foreach(var item in r.Node.Element(ns+"ListOfGoodService")?.Elements(ns+"GoodService")??[]){
                string Field(string k)=>item.Element(ns+k)?.Value??"";
                decimal Num(string k)=>Field(k)==""?0:decimal.Parse(Field(k),NumberStyles.Float,CultureInfo.InvariantCulture);
                count++; tax+=Num("TaxBase");vat+=Num("VAT");stlg+=Num("STLG");
                Put(detail,++line,n,r.Ref,Field("Name"),Num("Qty"),Field("Unit"),Num("Price"),Num("TotalDiscount"),Num("TaxBase"),Num("VAT"));
            }
            Put(head,n+1,n,r.Get("TaxInvoiceDate"),r.Ref,r.Name,r.Result.Type,r.Result.Number,r.Get("BuyerIDTKU"),count,tax,vat,stlg);
        }
        foreach(var ws in wb.Worksheets){
            ws.SheetView.FreezeRows(1);ws.RangeUsed()!.SetAutoFilter();
            ws.ColumnsUsed().Width=22;ws.Column(3).Width=40;
            var h=ws.Row(1).CellsUsed();h.Style.Fill.BackgroundColor=XLColor.FromHtml("#184E9F");
            h.Style.Font.Bold=true;h.Style.Font.FontColor=XLColor.White;
        }
        wb.SaveAs(path);
    }
}
