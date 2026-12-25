using ClosedXML.Excel;
using GymManagementDAL.Entities;

namespace GymManagementAPI.Infrastructure.Import
{
    /// <summary>
    /// The Excel file a gym fills in when its members aren't in another program: the columns the import reads,
    /// two example rows, the plans that exist, and the rules in Arabic.
    /// </summary>
    public static class MemberImportTemplate
    {
        public static void Write(string path, IReadOnlyList<Plan> plans)
        {
            using var workbook = new XLWorkbook();

            var sheet = workbook.AddWorksheet("Members");
            sheet.RightToLeft = true;
            for (var i = 0; i < ImportColumns.TemplateHeaders.Count; i++)
            {
                var (column, header) = ImportColumns.TemplateHeaders[i];
                var cell = sheet.Cell(1, i + 1);
                cell.Value = header;
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = column is ImportColumn.Name or ImportColumn.Phone
                    ? XLColor.FromHtml("#FDE68A")   // required
                    : column is ImportColumn.Email or ImportColumn.BirthDate or ImportColumn.Gender
                        ? XLColor.FromHtml("#E5E7EB") // optional
                        : XLColor.FromHtml("#DCFCE7"); // membership

                var data = sheet.Range(2, i + 1, 10_001, i + 1);
                if (column is ImportColumn.Phone)
                    data.Style.NumberFormat.Format = "@"; // text: Excel keeps the leading 0
                else if (column is ImportColumn.BirthDate or ImportColumn.StartDate or ImportColumn.EndDate)
                    data.Style.DateFormat.Format = "dd/mm/yyyy";
            }

            var plan = plans.FirstOrDefault()?.Name ?? "Monthly";
            object?[][] examples =
            [
                ["أحمد محمد علي", "01012345678", null, null, null, plan, new DateTime(2026, 12, 1), null, 300, 200, "كاش"],
                ["Sara Hassan", "01123456789", "sara@example.com", new DateTime(2000, 7, 2), "Female", plan, new DateTime(2026, 11, 15), new DateTime(2026, 12, 14), 450, null, "InstaPay"],
            ];
            for (var r = 0; r < examples.Length; r++)
            {
                for (var c = 0; c < examples[r].Length; c++)
                {
                    var cell = sheet.Cell(r + 2, c + 1);
                    cell.Value = examples[r][c] switch
                    {
                        null => Blank.Value,
                        DateTime d => d,
                        int n => n,
                        var v => v.ToString(),
                    };
                    cell.Style.Font.FontColor = XLColor.Gray;
                }
            }
            sheet.Columns().Width = 22;
            sheet.SheetView.FreezeRows(1);

            var plansSheet = workbook.AddWorksheet("Plans");
            plansSheet.Cell(1, 1).Value = "Plan (write it like this)";
            plansSheet.Cell(1, 2).Value = "الاسم بالعربي";
            plansSheet.Cell(1, 3).Value = "Days";
            plansSheet.Cell(1, 4).Value = "Price";
            plansSheet.Row(1).Style.Font.Bold = true;
            for (var i = 0; i < plans.Count; i++)
            {
                plansSheet.Cell(i + 2, 1).Value = plans[i].Name;
                plansSheet.Cell(i + 2, 2).Value = plans[i].NameAr ?? "";
                plansSheet.Cell(i + 2, 3).Value = plans[i].DurationDays;
                plansSheet.Cell(i + 2, 4).Value = plans[i].Price;
            }
            plansSheet.Columns().AdjustToContents();

            var help = workbook.AddWorksheet("اقرأني");
            help.RightToLeft = true;
            string[] lines =
            [
                "إزاي تملا الملف",
                "",
                "• كل صف = عضو. امسح الصفين الرماديين (أمثلة) قبل ما تبعت الملف.",
                "• الأعمدة الصفرا لازم تتملي: الاسم والموبايل بس.",
                "• الإيميل وتاريخ الميلاد والجنس (الرمادي) اختياري. الإيميل مطلوب بس لو العضو هيعمل حساب على الموقع.",
                "• الأعمدة الخضرا للاشتراك: لو العضو ملوش اشتراك سيبها فاضية.",
                "• الموبايل: رقم مصري 11 رقم (01xxxxxxxxx). المسافات و+20 مش مشكلة.",
                "• التواريخ: يوم/شهر/سنة، زي 31/12/2026.",
                "• الجنس: ذكر أو أنثى (أو Male / Female).",
                "• الباقة: بنفس الاسم اللي في شيت Plans بالظبط (عربي أو إنجليزي).",
                "• نهاية الاشتراك: آخر يوم العضو يقدر يدخل فيه. لو فاضية بتتحسب من مدة الباقة.",
                "• المدفوع: المبلغ اللي دفعه في الاشتراك ده. الباقي: اللي لسه عليه (السعر = المدفوع + الباقي).",
                "• لو المدفوع والباقي فاضيين: الاشتراك بيتسجل بسعر الباقة ومن غير دفعة.",
                "• طريقة الدفع: كاش، فيزا، InstaPay، محفظة، تحويل بنكي. لو فاضية = كاش.",
                "• عضو ليه أكتر من اشتراك قديم: كرر الصف بنفس الموبايل، صف لكل اشتراك، من غير تداخل في التواريخ.",
            ];
            for (var i = 0; i < lines.Length; i++)
                help.Cell(i + 1, 1).Value = lines[i];
            help.Cell(1, 1).Style.Font.Bold = true;
            help.Cell(1, 1).Style.Font.FontSize = 14;
            help.Column(1).Width = 110;

            workbook.SaveAs(path);
        }
    }
}
