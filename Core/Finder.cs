using System.Text.RegularExpressions;

namespace Faktur;

public static class Finder
{
    public static readonly string[] Modes = ["Otomatis","Nomor baris","Invoice","Card Code","Nama customer","RefDesc"];
    public record Result(HashSet<Row> Hits, List<string> Missing, List<string> Matches);

    public static Result Search(List<Row> rows, string input, int mode)
    {
        var result = new Result([], [], []);
        var seen = new HashSet<(int,string)>();
        foreach (string line in input.Split(['\r','\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var error = Regex.Match(line, @"^(?:(?:line|baris)\s*[:#]?\s*)?([0-9]+)(?:\s+|\s*[:|]\s*)(?=(?:Buyer\w*|NPWP|NITKU|NIK|RefDesc|TaxInvoice\w*|terdapat|Nomor\s+Identitas)\b)", RegexOptions.IgnoreCase);
            if (mode is 0 or 1 && error.Success)
            {
                seen.Add((1,error.Groups[1].Value));
                continue;
            }
            bool numbers = Regex.IsMatch(line, @"^[0-9\s,;]+$");
            var parts = mode is 4 or 5 ? new[]{line} :
                Regex.Split(line, numbers || mode is 1 or 2 or 3 ? @"[\s,;]+" : @"[\t;]+");
            foreach (var part in parts)
                if (part.Trim() != "") seen.Add((mode,part.Trim()));
        }
        if (seen.Count == 0) throw new InvalidDataException("Masukkan kata kunci pencarian.");
        foreach (var (kind,key) in seen)
        {
            var groups = new Dictionary<int,List<Row>>();
            bool numeric = int.TryParse(key,out int lineNo) && lineNo > 0;
            for (int k=1;k<=5;k++)
            {
                if (kind!=0 && k!=kind) continue;
                var hits = rows.Where(r=>k switch {
                    1 => numeric && r.Start<=lineNo && lineNo<=r.End,
                    2 => r.Invoice.Equals(key,StringComparison.OrdinalIgnoreCase),
                    3 => r.Code.Equals(key,StringComparison.OrdinalIgnoreCase),
                    4 => kind==4 ? r.Name.Contains(key,StringComparison.OrdinalIgnoreCase) :
                        r.Name.Equals(key,StringComparison.OrdinalIgnoreCase) ||
                        (!key.Any(char.IsDigit) && r.Name.Contains(key,StringComparison.OrdinalIgnoreCase)),
                    _ => r.Ref.Equals(key,StringComparison.OrdinalIgnoreCase)
                }).ToList();
                if(hits.Count>0) groups.Add(k,hits);
            }
            if(groups.Count>1)
                throw new InvalidDataException($"{key} cocok dengan {string.Join(" dan ",groups.Keys.Select(k=>Modes[k]))}. Pilih mode khusus lalu cari ulang.");
            if(groups.Count==0){ result.Missing.Add(key); continue; }
            var group = groups.Single();
            if(group.Key==1 && group.Value.Count>1)
                throw new InvalidDataException($"Baris {key} memuat beberapa faktur. Buka satu XML atau gunakan invoice.");
            result.Hits.UnionWith(group.Value);
            result.Matches.Add($"{Modes[group.Key]} {key} ({group.Value.Count})");
        }
        return result;
    }
}
