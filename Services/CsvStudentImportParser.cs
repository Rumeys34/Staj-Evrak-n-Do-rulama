using System.Globalization;
using System.Text;
using Microsoft.VisualBasic.FileIO;
using StajEvrakDogrulama.Models;

namespace StajEvrakDogrulama.Services;

public sealed class CsvStudentImportParser : IStudentImportParser
{
    public bool CanParse(string extension)
    {
        return extension.Equals(
            ".csv",
            StringComparison.OrdinalIgnoreCase);
    }

    public IReadOnlyList<StudentImportRow> Parse(Stream stream)
    {
        using var reader = new StreamReader(
            stream,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true,
            leaveOpen: true);

        var content = reader.ReadToEnd();

        if (string.IsNullOrWhiteSpace(content)) return [];
        var firstLine = content.Split(['\r', '\n'], 2)[0];
        using var parser = new TextFieldParser(new StringReader(content))
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = false
        };
        parser.SetDelimiters(firstLine.Contains(';') && !firstLine.Contains(',') ? ";" : ",");
        var headers = (parser.ReadFields() ?? [])
            .Select(header => header.Trim())
            .ToList();

        var students = new List<StudentImportRow>();

        while (!parser.EndOfData)
        {
            var lineNumber = (int)parser.LineNumber;
            var values = (parser.ReadFields() ?? []).ToList();

            string GetValue(string columnName)
            {
                var index = headers.FindIndex(
                    header => header.Equals(
                        columnName,
                        StringComparison.OrdinalIgnoreCase));

                if (index < 0 || index >= values.Count)
                {
                    return string.Empty;
                }

                return values[index].Trim();
            }

            var dogumTarihiText =
                GetValue("DogumTarihi");

            DateTime? birthDate = null;

            if (DateTime.TryParse(
                    dogumTarihiText,
                    CultureInfo.GetCultureInfo("tr-TR"),
                    DateTimeStyles.None,
                    out var parsedDate))
            {
                birthDate = parsedDate;
            }

            var stajGunText =
                GetValue("OncekiStajGunSayisi");

            int internshipDays = 0;

            if (!int.TryParse(
                    stajGunText,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out internshipDays))
            {
                int.TryParse(
                    stajGunText,
                    NumberStyles.Integer,
                    CultureInfo.GetCultureInfo("tr-TR"),
                    out internshipDays);
            }

            students.Add(
                new StudentImportRow
                {
                        RowNumber = lineNumber,

                    AdSoyad =
                        GetValue("AdSoyad"),

                    KullaniciAdi =
                        GetValue("KullaniciAdi"),

                    Eposta =
                        GetValue("Eposta"),

                    TcKimlikNo =
                        GetValue("TcKimlikNo"),

                    OgrenciNo =
                        GetValue("OgrenciNo"),

                    Bolum =
                        GetValue("Bolum"),

                    TelefonNo =
                        GetValue("TelefonNo"),

                    IkametgahAdresi =
                        GetValue("IkametgahAdresi"),

                    DogumTarihi =
                        birthDate,

                    TeslimYili =
                        GetValue("TeslimYili"),

                    OncekiStajGunSayisi =
                        internshipDays,

                    Uyruk =
                        GetValue("Uyruk"),

                    SaglikYardimiDurumu =
                        GetValue("SaglikYardimiDurumu")
                });
        }

        return students;
    }

    private static List<string> SplitCsvLine(string line)
    {
        var fields = new List<string>();

        var currentField =
            new StringBuilder();

        var insideQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var character = line[i];

            if (character == '"' &&
                insideQuotes &&
                i + 1 < line.Length &&
                line[i + 1] == '"')
            {
                currentField.Append('"');
                i++;

                continue;
            }

            if (character == '"')
            {
                insideQuotes = !insideQuotes;

                continue;
            }

            if (character == ',' &&
                !insideQuotes)
            {
                fields.Add(
                    currentField.ToString());

                currentField.Clear();

                continue;
            }

            currentField.Append(character);
        }

        fields.Add(
            currentField.ToString());

        return fields;
    }
}
