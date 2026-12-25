using System.Text;

namespace GymManagementAPI.Infrastructure.Import
{
    /// <summary>
    /// The columns the member import understands. Only Name and Phone are required; email, birth date and
    /// gender are optional for members, and the membership columns are needed only for members who have one.
    /// </summary>
    public enum ImportColumn
    {
        Name,
        Phone,
        Email,
        BirthDate,
        Gender,
        Plan,
        StartDate,
        EndDate,
        Amount,
        PaymentMethod,
        /// <summary>What the member still owes for that membership.</summary>
        Remaining,
        /// <summary>The membership's full price (when it differs from the plan's, e.g. a discount).</summary>
        Price,
        /// <summary>The kind of plan, e.g. Gym / Fitness: matched together with Plan ("Fitness" + "Monthly").</summary>
        PlanType,
    }

    /// <summary>
    /// Header names, in English and Arabic, that mean each column. Headers are compared after <see cref="Key"/>:
    /// any case, without spaces, "_", "-" or Arabic tatweel, and with the alef forms unified. A header like
    /// "الاسم / Name" (the template's) matches through either part. Add aliases here when a gym's export uses
    /// other words.
    /// </summary>
    public static class ImportColumns
    {
        private static readonly Dictionary<ImportColumn, string[]> Aliases = new()
        {
            [ImportColumn.Name] = ["name", "fullname", "membername", "الاسم", "اسمالعضو", "الاسمبالكامل", "اسم"],
            [ImportColumn.Phone] = ["phone", "mobile", "phonenumber", "mobilenumber", "tel", "التليفون", "الهاتف",
                "الموبايل", "رقمالتليفون", "رقمالموبايل", "رقمالهاتف", "الرقم", "موبايل", "تليفون"],
            [ImportColumn.Email] = ["email", "mail", "emailaddress", "الايميل", "البريد", "البريدالالكتروني", "ايميل"],
            [ImportColumn.BirthDate] = ["birthdate", "dateofbirth", "dob", "birthday", "تاريخالميلاد", "الميلاد"],
            // "النوع" is the plan type (gym / fitness) in many Egyptian gym sheets; a gender written there is still
            // recognized by its values (see MemberImporter).
            [ImportColumn.Gender] = ["gender", "sex", "الجنس", "ذكرانثي"],
            [ImportColumn.Plan] = ["plan", "package", "subscription", "membership", "planname", "الباقه", "الاشتراك",
                "نوعالاشتراك", "الباقة"],
            [ImportColumn.StartDate] = ["startdate", "start", "from", "joindate", "بدايهالاشتراك", "بدايةالاشتراك",
                "تاريخالبدايه", "تاريخالبداية", "البدايه", "البداية", "من"],
            [ImportColumn.EndDate] = ["enddate", "end", "to", "expiry", "expirydate", "expires", "نهايهالاشتراك",
                "نهايةالاشتراك", "تاريخالانتهاء", "تاريخالنهايه", "تاريخالنهاية", "النهايه", "النهاية", "الي", "الى"],
            [ImportColumn.Amount] = ["amount", "amountpaid", "paid", "المدفوع", "المبلغ", "المبلغالمدفوع", "دفع", "مدفوع"],
            [ImportColumn.PaymentMethod] = ["paymentmethod", "method", "payment", "طريقهالدفع", "طريقةالدفع", "الدفع"],
            [ImportColumn.Remaining] = ["remaining", "balance", "due", "amountdue", "rest", "الباقي", "المتبقي", "باقي",
                "متبقي", "الباقيعليه", "المتبقيعليه", "عليه", "المستحق"],
            [ImportColumn.Price] = ["price", "total", "fee", "fees", "السعر", "سعرالاشتراك", "قيمهالاشتراك", "القيمه",
                "الاجمالي", "اجمالي"],
            [ImportColumn.PlanType] = ["type", "plantype", "category", "section", "kind", "النوع", "القسم", "نوعالعضويه",
                "جيمولافيتنس", "جيمولافيتنيس"],
        };

        /// <summary>The header to write in the template (Arabic / English).</summary>
        public static readonly IReadOnlyList<(ImportColumn Column, string Header)> TemplateHeaders =
        [
            (ImportColumn.Name, "الاسم / Name"),
            (ImportColumn.Phone, "الموبايل / Phone"),
            (ImportColumn.Email, "الإيميل / Email"),
            (ImportColumn.BirthDate, "تاريخ الميلاد / BirthDate"),
            (ImportColumn.Gender, "الجنس / Gender"),
            (ImportColumn.Plan, "الباقة / Plan"),
            (ImportColumn.StartDate, "بداية الاشتراك / StartDate"),
            (ImportColumn.EndDate, "نهاية الاشتراك / EndDate"),
            (ImportColumn.Amount, "المدفوع / Amount"),
            (ImportColumn.Remaining, "الباقي / Remaining"),
            (ImportColumn.PaymentMethod, "طريقة الدفع / PaymentMethod"),
        ];

        private static readonly Dictionary<string, ImportColumn> ByKey = Aliases
            .SelectMany(a => a.Value.Select(alias => (Key: Key(alias), a.Key)))
            .DistinctBy(x => x.Key)
            .ToDictionary(x => x.Key, x => x.Item2);

        /// <summary>Which column a header is, or null when it isn't one we import (it is ignored).</summary>
        public static ImportColumn? Find(string header)
        {
            foreach (var part in header.Split('/', '|', '\\'))
                if (ByKey.TryGetValue(Key(part), out var column))
                    return column;
            return null;
        }

        /// <summary>Lower case; no spaces, "_", "-", "." or tatweel; أ إ آ → ا, ة → ه, ى → ي.</summary>
        public static string Key(string text)
        {
            var sb = new StringBuilder(text.Length);
            foreach (var c in text.Trim().ToLowerInvariant())
            {
                switch (c)
                {
                    case ' ' or '_' or '-' or '.' or '\u0640' or '\u00A0' or ':' or '*':
                        continue;
                    case 'أ' or 'إ' or 'آ':
                        sb.Append('ا');
                        break;
                    case 'ة':
                        sb.Append('ه');
                        break;
                    case 'ى':
                        sb.Append('ي');
                        break;
                    default:
                        sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
