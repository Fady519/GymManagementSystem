using GymManagementDAL.Data.Contexts;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace GymManagementDAL.Data.SeedData
{
    /// <summary>
    /// Tops up an existing demo database (made by <see cref="DemoDataSeeding"/>) so every list in the live demo
    /// has at least ~5 rows: special hours, plan features, bios, Arabic texts, payments with references
    /// (InstaPay / Vodafone Cash / Etisalat Cash / bank transfer / card POS), self-service payment requests in
    /// every state, frozen and expiring-soon memberships, a full 7-day class schedule (+ cancelled classes),
    /// today's check-ins (incl. refused scans), visits for the demo member, and the empty gym settings.
    ///
    /// Run it once (it is never run automatically; it applies pending migrations first):
    ///   dotnet run --project GymManagementAPI -- --seed-demo-extras
    /// Against another database (the command line wins over User Secrets and appsettings):
    ///   dotnet run --project GymManagementAPI -- --seed-demo-extras --ConnectionStrings:DefaultConnection="Server=.;Database=OtherDb;Trusted_Connection=true;TrustServerCertificate=true"
    /// or with the environment variable (PowerShell):
    ///   $env:ConnectionStrings__DefaultConnection = "Server=...;Database=...;..."
    ///   dotnet run --project GymManagementAPI -- --seed-demo-extras
    ///
    /// - IDEMPOTENT and ADDITIVE: it never deletes rows and never changes existing values. Every step first checks
    ///   whether the data is already "full enough" and only then inserts. The only updates fill EMPTY columns:
    ///   empty gym settings fields, missing Arabic names/descriptions, empty trainer bios, plans without features.
    /// - A second run adds nothing and returns <see cref="NothingToAdd"/>.
    /// - Needs the base demo data (admin@demo.gym and member@demo.gym); new people use the "@demo.gym" domain.
    /// - Follows the same rules as the services: one running membership per member (+ at most one queued renewal),
    ///   no overlapping classes for a trainer, a session's category is its trainer's speciality, capacity within the
    ///   gym's maximum, one allowed check-in per member per day, special-hours periods never overlap.
    /// - All dates are relative to "now"; local times use the gym's time zone. Fixed random seed.
    /// </summary>
    public static class DemoDataExtrasSeeding
    {
        public const string NothingToAdd = "Demo extras: nothing to add.";
        public const string MissingBaseData = "Demo extras not seeded: run --seed-demo first (the demo admin or demo member is missing).";

        public const int MinimumRows = 5;
        public const int ScheduleDays = 7;
        public const int MinimumClassesPerDay = 3;

        public static async Task<string> SeedAsync(GymDbContext db, TimeZoneInfo gymZone, DateTime utcNow, CancellationToken ct = default)
        {
            var adminId = await db.Users.Where(u => u.Email == DemoDataSeeding.AdminEmail).Select(u => (int?)u.Id).FirstOrDefaultAsync(ct);
            var demoMember = await db.Members.FirstOrDefaultAsync(m => m.Email == DemoDataSeeding.MemberEmail, ct);
            if (adminId is null || demoMember is null)
                return MissingBaseData;

            var builder = new ExtrasBuilder(db, gymZone, utcNow, adminId.Value, demoMember);
            await builder.RunAsync(ct);

            if (builder.Log.Count == 0)
                return NothingToAdd;

            // One SaveChanges = one transaction: either every extra is saved, or none of them.
            await db.SaveChangesAsync(ct);
            return "Demo extras added: " + string.Join("; ", builder.Log) + ".";
        }

        private sealed class ExtrasBuilder(GymDbContext db, TimeZoneInfo zone, DateTime now, int adminId, Member demoMember)
        {
            #region Texts

            private static readonly string[] MaleNames = ["Ahmed", "Mohamed", "Youssef", "Mostafa", "Mahmoud", "Hassan", "Amr", "Tarek", "Khaled", "Ali", "Ziad", "Hazem", "Sherif", "Adham", "Seif", "Marwan", "Belal", "Islam", "Hossam", "Nader"];
            private static readonly string[] FemaleNames = ["Nour", "Mariam", "Salma", "Yasmin", "Habiba", "Farida", "Aya", "Rana", "Dina", "Menna", "Hana", "Laila", "Malak", "Jana", "Reem", "Nada", "Sara", "Heba", "Rawan", "Esraa"];
            private static readonly string[] LastNames = ["Hassan", "Mahmoud", "Ibrahim", "Mostafa", "Adel", "Fathy", "Samir", "Nabil", "Gamal", "Saad", "Fouad", "Ashraf", "Salah", "Hamdy", "Kamal", "Yassin", "Ezzat", "Lotfy", "Zaki", "Shawky"];
            private static readonly (string City, string Street)[] Streets =
            [
                ("Cairo", "Abbas El Akkad St"), ("Cairo", "Makram Ebeid St"), ("Cairo", "Mostafa El Nahas St"), ("Cairo", "El Tayaran St"),
                ("Giza", "Faisal St"), ("Giza", "Gameat El Dowal St"),
            ];

            private static readonly Dictionary<string, string[]> ClassNames = new(StringComparer.OrdinalIgnoreCase)
            {
                ["General Fitness"] = ["Full Body Strength", "Cardio Burn", "Core and Mobility"],
                ["Yoga"] = ["Morning Yoga Flow", "Power Yoga", "Stretch and Relax"],
                ["Boxing"] = ["Boxing Basics", "Boxing Conditioning", "Pads and Footwork"],
                ["CrossFit"] = ["CrossFit WOD", "HIIT Circuit", "Olympic Lifting"],
            };

            private static readonly Dictionary<string, string> ClassNamesAr = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Full Body Strength"] = "قوة الجسم بالكامل",
                ["Cardio Burn"] = "كارديو لحرق الدهون",
                ["Core and Mobility"] = "عضلات البطن والمرونة",
                ["Morning Yoga Flow"] = "يوجا الصباح",
                ["Power Yoga"] = "باور يوجا",
                ["Stretch and Relax"] = "إطالة واسترخاء",
                ["Boxing Basics"] = "أساسيات الملاكمة",
                ["Boxing Conditioning"] = "لياقة الملاكمة",
                ["Pads and Footwork"] = "وسائد الملاكمة وحركة القدمين",
                ["CrossFit WOD"] = "تمرين كروس فت اليومي",
                ["HIIT Circuit"] = "دائرة تمارين عالية الشدة",
                ["Olympic Lifting"] = "رفع أثقال أولمبي",
                ["Group Training"] = "تدريب جماعي",
            };

            private static readonly Dictionary<string, (string NameAr, string DescriptionAr)> CategoriesAr = new(StringComparer.OrdinalIgnoreCase)
            {
                ["General Fitness"] = ("لياقة عامة", "تمارين القوة والكارديو لتحسين اللياقة العامة."),
                ["Yoga"] = ("يوجا", "حصص يوجا للمرونة والتوازن والاسترخاء."),
                ["Boxing"] = ("ملاكمة", "أساسيات الملاكمة والتمارين على الوسائد واللياقة."),
                ["CrossFit"] = ("كروس فت", "تمارين وظيفية عالية الشدة لبناء القوة والتحمل."),
            };

            private static readonly Dictionary<string, (string NameAr, string DescriptionAr)> PlansAr = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Basic Plan"] = ("الباقة الأساسية", "استخدام أجهزة الصالة خلال ساعات العمل"),
                ["Standard Plan"] = ("الباقة القياسية", "أجهزة الصالة وحصتان جماعيتان أسبوعيًا"),
                ["Premium Plan"] = ("الباقة المميزة", "استخدام غير محدود للأجهزة والحصص والساونا"),
                ["Annual Plan"] = ("الباقة السنوية", "اشتراك عام كامل مع جلسات مدرب شخصي"),
            };

            private static readonly Dictionary<string, (string En, string Ar)> TrainerBios = new(StringComparer.OrdinalIgnoreCase)
            {
                ["General Fitness"] = ("Strength and conditioning for every level.", "تمارين القوة واللياقة لكل المستويات."),
                ["Yoga"] = ("Yoga for flexibility, balance and calm.", "يوجا للمرونة والتوازن والهدوء."),
                ["Boxing"] = ("Boxing technique, pads and conditioning.", "أساسيات الملاكمة والتمارين على الوسائد واللياقة."),
                ["CrossFit"] = ("High-intensity functional training.", "تدريب وظيفي عالي الشدة."),
            };
            private static readonly (string En, string Ar) DefaultBio = ("Group classes and coaching for all levels.", "حصص جماعية وتدريب لكل المستويات.");

            #endregion

            private readonly Random _random = new(2027); // fixed seed: the same data shape on every database
            private readonly DateOnly _today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(now, DateTimeKind.Utc), zone));

            private GymSettings _settings = null!;
            private List<Plan> _plans = null!;          // active plans, cheapest first
            private List<Trainer> _trainers = null!;
            private List<Member> _members = null!;
            private readonly Dictionary<Member, List<Membership>> _memberships = [];
            private readonly HashSet<Member> _touched = [];   // members that already got an extra (spread the data)
            private readonly HashSet<string> _phones = [];
            private readonly HashSet<string> _emails = new(StringComparer.OrdinalIgnoreCase);
            private readonly HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase);
            private List<Session> _sessions = null!;    // scheduled + cancelled, from 7 days ago to 9 days ahead (and the new ones)
            private List<CheckIn> _checkIns = null!;    // the last 35 days (and the new ones)
            private List<OpeningHours> _openingHours = null!;
            private List<SpecialHours> _specialHours = null!;
            private int _sessionMinutes;
            private int _maxCapacity;

            public List<string> Log { get; } = [];

            public async Task RunAsync(CancellationToken ct)
            {
                await LoadAsync(ct);

                FillSettings();
                FillArabicTexts();
                await FillSessionArabicAsync(ct);
                FillTrainerBios();
                FillPlanFeatures();
                AddSpecialHours();

                if (_plans.Count == 0)
                    return; // nothing can be bought without an active plan

                await AddPaymentsWithReferencesAsync(ct);
                await AddPaymentRequestsAsync(ct);
                AddFrozenMemberships();
                AddExpiringSoonMemberships();
                AddUpcomingClasses();
                await AddCancelledClassesAsync(ct);
                AddDemoMemberVisits();
                AddTodaysCheckIns();
            }

            private async Task LoadAsync(CancellationToken ct)
            {
                _settings = await db.GymSettings.FirstAsync(s => s.Id == GymSettings.SingletonId, ct);
                // All plans and categories are tracked (their empty Arabic texts / features may be filled).
                var allPlans = await db.Plans.OrderBy(p => p.Price).ThenBy(p => p.Id).ToListAsync(ct);
                _plans = allPlans.Where(p => p.IsActive).ToList();
                await db.Categories.LoadAsync(ct);
                _trainers = await db.Trainers.Include(t => t.Category).OrderBy(t => t.Id).ToListAsync(ct);
                _members = await db.Members.OrderBy(m => m.Id).ToListAsync(ct);

                var memberships = await db.Memberships.Include(m => m.Freezes).ToListAsync(ct);
                var byId = _members.ToDictionary(m => m.Id);
                foreach (var member in _members)
                    _memberships[member] = [];
                foreach (var membership in memberships)
                {
                    if (byId.TryGetValue(membership.MemberId, out var member))
                        _memberships[member].Add(membership);
                }

                _phones.UnionWith(await db.Members.IgnoreQueryFilters().Select(m => m.Phone)
                    .Concat(db.Trainers.IgnoreQueryFilters().Select(t => t.Phone)).ToListAsync(ct));
                _emails.UnionWith(await db.Members.IgnoreQueryFilters().Select(m => m.Email).ToListAsync(ct));
                _names.UnionWith(_members.Select(m => m.Name));

                var from = Utc(_today.AddDays(-7), 0);
                var to = Utc(_today.AddDays(ScheduleDays + 2), 0);
                _sessions = await db.Sessions.AsNoTracking().Where(s => s.StartDate < to && s.EndDate > from).ToListAsync(ct);

                var since = _today.AddDays(-35);
                _checkIns = await db.CheckIns.AsNoTracking().Where(c => c.Day >= since).ToListAsync(ct);

                _openingHours = await db.OpeningHours.AsNoTracking().ToListAsync(ct);
                _specialHours = await db.SpecialHours.AsNoTracking().ToListAsync(ct);

                _sessionMinutes = Math.Clamp(60, _settings.MinSessionMinutes, _settings.MaxSessionMinutes);
                _maxCapacity = Math.Clamp(_settings.MaxSessionCapacity, 1, 25);
            }

            #region Fill empty columns

            private void FillSettings()
            {
                var s = _settings;
                var filled = 0;

                void Fill(Func<string?> get, Action<string> set, string value)
                {
                    if (string.IsNullOrWhiteSpace(get()))
                    {
                        set(value);
                        filled++;
                    }
                }

                var name = s.GymName;
                Fill(() => s.TaglineEn, v => s.TaglineEn = v, "Train smarter, feel stronger.");
                Fill(() => s.TaglineAr, v => s.TaglineAr = v, "تمرّن بذكاء، واشعر بقوة أكبر.");
                Fill(() => s.HeroTitleEn, v => s.HeroTitleEn = v, "Your neighbourhood gym in Nasr City");
                Fill(() => s.HeroTitleAr, v => s.HeroTitleAr = v, "صالتك الرياضية في مدينة نصر");
                Fill(() => s.HeroSubtitleEn, v => s.HeroSubtitleEn = v,
                    "Equipment for strength and cardio, group classes and friendly coaches. Book your class online and check in with your QR code.");
                Fill(() => s.HeroSubtitleAr, v => s.HeroSubtitleAr = v,
                    "أجهزة للقوة والكارديو وحصص جماعية ومدربون ودودون. احجز حصتك أونلاين وادخل بكود QR الخاص بك.");
                Fill(() => s.AboutEn, v => s.AboutEn = v,
                    $"{name} is a community gym in Nasr City, Cairo. Members train on the gym floor with free weights and machines, "
                    + "join group classes in fitness, yoga, boxing and CrossFit, and choose the membership plan that fits their schedule. "
                    + "Classes can be booked online, and every visit is a quick QR check-in at reception.");
                Fill(() => s.AboutAr, v => s.AboutAr = v,
                    $"{name} صالة رياضية في مدينة نصر بالقاهرة. يتمرن الأعضاء في صالة الأجهزة بالأوزان الحرة والأجهزة، "
                    + "ويشاركون في حصص جماعية للياقة واليوجا والملاكمة والكروس فت، ويختارون الباقة المناسبة لمواعيدهم. "
                    + "يمكن حجز الحصص أونلاين، والدخول يتم بمسح كود QR عند الاستقبال.");
                Fill(() => s.MapEmbedUrl, v => s.MapEmbedUrl = v, "https://www.google.com/maps?q=Nasr+City,+Cairo&output=embed");

                // A payment method is switched on only together with its (empty) details, never the other way round.
                if (!s.InstaPayEnabled && string.IsNullOrWhiteSpace(s.InstaPayAddress))
                {
                    s.InstaPayEnabled = true;
                    s.InstaPayAddress = "powerfitness@instapay";
                    filled += 2;
                }
                if (!s.WalletEnabled && string.IsNullOrWhiteSpace(s.WalletNumbers))
                {
                    s.WalletEnabled = true;
                    s.WalletNumbers = "Vodafone Cash: 0100 000 0000\nEtisalat Cash: 0110 000 0000";
                    filled += 2;
                }
                if (!s.BankTransferEnabled && string.IsNullOrWhiteSpace(s.BankDetailsEn) && string.IsNullOrWhiteSpace(s.BankDetailsAr))
                {
                    s.BankTransferEnabled = true;
                    s.BankDetailsEn = $"Bank: (bank name)\nAccount name: {name}\nAccount number: 0000 0000 0000 0000\nIBAN: EG00 0000 0000 0000 0000 0000 0000 0";
                    s.BankDetailsAr = $"البنك: (اسم البنك)\nاسم الحساب: {name}\nرقم الحساب: 0000 0000 0000 0000\nرقم الآيبان: EG00 0000 0000 0000 0000 0000 0000 0";
                    filled += 3;
                }
                Fill(() => s.PaymentNotesEn, v => s.PaymentNotesEn = v,
                    "After paying, send a payment request from your account with the reference number of the transfer. "
                    + "Reception checks it and activates your membership.");
                Fill(() => s.PaymentNotesAr, v => s.PaymentNotesAr = v,
                    "بعد الدفع، أرسل طلب دفع من حسابك مع الرقم المرجعي للتحويل. "
                    + "يراجعه الاستقبال ويفعّل اشتراكك.");

                if (filled > 0)
                    Log.Add($"{filled} empty gym settings fields filled");
            }

            private void FillArabicTexts()
            {
                var filled = 0;

                foreach (var plan in db.Plans.Local.Where(p => !p.IsDeleted).ToList())
                {
                    PlansAr.TryGetValue(plan.Name, out var known);
                    if (string.IsNullOrWhiteSpace(plan.NameAr))
                    {
                        plan.NameAr = known.NameAr ?? (plan.DurationDays == 365 ? "الباقة السنوية" : $"باقة {plan.DurationDays} يومًا");
                        filled++;
                    }
                    if (string.IsNullOrWhiteSpace(plan.DescriptionAr))
                    {
                        plan.DescriptionAr = known.DescriptionAr ?? $"اشتراك لمدة {plan.DurationDays} يومًا";
                        filled++;
                    }
                }

                foreach (var category in _trainers.Select(t => t.Category).Concat(db.Categories.Local).Distinct().ToList())
                {
                    if (!CategoriesAr.TryGetValue(category.Name, out var known))
                    {
                        if (string.IsNullOrWhiteSpace(category.DescriptionAr) && !string.IsNullOrWhiteSpace(category.NameAr))
                        {
                            category.DescriptionAr = $"حصص {category.NameAr}";
                            filled++;
                        }
                        continue;
                    }
                    if (string.IsNullOrWhiteSpace(category.NameAr))
                    {
                        category.NameAr = known.NameAr;
                        filled++;
                    }
                    if (string.IsNullOrWhiteSpace(category.DescriptionAr))
                    {
                        category.DescriptionAr = known.DescriptionAr;
                        filled++;
                    }
                }

                if (filled > 0)
                    Log.Add($"{filled} missing Arabic plan/category names and descriptions filled");
            }

            private async Task FillSessionArabicAsync(CancellationToken ct)
            {
                var known = ClassNamesAr.Keys.ToList();
                var sessions = await db.Sessions
                    .Where(s => (s.DescriptionAr == null || s.DescriptionAr == "") && known.Contains(s.Description))
                    .ToListAsync(ct);

                foreach (var session in sessions)
                    session.DescriptionAr = ClassNamesAr[session.Description];

                if (sessions.Count > 0)
                    Log.Add($"{sessions.Count} class Arabic names filled");
            }

            private void FillTrainerBios()
            {
                var filled = 0;
                foreach (var trainer in _trainers)
                {
                    var bio = TrainerBios.GetValueOrDefault(trainer.Category.Name, DefaultBio);
                    if (string.IsNullOrWhiteSpace(trainer.BioEn))
                    {
                        trainer.BioEn = bio.En;
                        filled++;
                    }
                    if (string.IsNullOrWhiteSpace(trainer.BioAr))
                    {
                        trainer.BioAr = bio.Ar;
                        filled++;
                    }
                }

                if (filled > 0)
                    Log.Add($"{filled} empty trainer bios filled");
            }

            /// <summary>3–5 bilingual lines per plan, richer for the more expensive plans (only plans that have none).</summary>
            private void FillPlanFeatures()
            {
                static PlanFeature F(string en, string ar) => new() { TextEn = en, TextAr = ar };

                List<PlanFeature>[] tiers =
                [
                    [F("Gym floor and equipment", "صالة الأجهزة والمعدات"), F("Locker rooms", "غرف تغيير الملابس"), F("QR check-in", "دخول بكود QR")],
                    [F("Gym floor and equipment", "صالة الأجهزة والمعدات"), F("2 group classes a week", "حصتان جماعيتان أسبوعيًا"),
                        F("Locker rooms", "غرف تغيير الملابس"), F("QR check-in", "دخول بكود QR")],
                    [F("Gym floor and equipment", "صالة الأجهزة والمعدات"), F("Unlimited group classes", "حصص جماعية بلا حدود"),
                        F("Sauna", "الساونا"), F("Online class booking", "حجز الحصص أونلاين")],
                    [F("Gym floor and equipment", "صالة الأجهزة والمعدات"), F("Unlimited group classes", "حصص جماعية بلا حدود"),
                        F("Personal trainer sessions", "جلسات مع مدرب شخصي"), F("Sauna", "الساونا"), F("Online class booking", "حجز الحصص أونلاين")],
                ];

                var plans = db.Plans.Local.Where(p => !p.IsDeleted).OrderBy(p => p.Price).ThenBy(p => p.Id).ToList();
                var filled = 0;
                for (var i = 0; i < plans.Count; i++)
                {
                    if (plans[i].Features.Count > 0)
                        continue;

                    var tier = plans.Count == 1 ? 0 : (int)Math.Round(i * (tiers.Length - 1.0) / (plans.Count - 1));
                    plans[i].Features = [.. tiers[tier].Select(f => F(f.TextEn!, f.TextAr!))];
                    filled++;
                }

                if (filled > 0)
                    Log.Add($"features for {filled} plans");
            }

            #endregion

            #region Special hours

            /// <summary>Upcoming Ramadan-style reduced hours and an Eid closure right after (never overlapping existing periods).</summary>
            private void AddSpecialHours()
            {
                if (_specialHours.Count >= 2)
                    return;

                const int ramadanDays = 28;
                const int eidDays = 3;

                var start = _today.AddDays(21);
                for (var attempt = 0; attempt < 60; attempt++, start = start.AddDays(7))
                {
                    var ramadanEnd = start.AddDays(ramadanDays - 1);
                    var eidStart = ramadanEnd.AddDays(1);
                    var eidEnd = eidStart.AddDays(eidDays - 1);

                    if (_specialHours.Any(s => s.StartDate <= eidEnd && start <= s.EndDate))
                        continue;

                    db.SpecialHours.AddRange(
                        new SpecialHours
                        {
                            StartDate = start,
                            EndDate = ramadanEnd,
                            LabelEn = "Ramadan hours",
                            LabelAr = "مواعيد رمضان",
                            OpensAt = new TimeOnly(12, 0),
                            ClosesAt = new TimeOnly(22, 0),
                        },
                        new SpecialHours
                        {
                            StartDate = eidStart,
                            EndDate = eidEnd,
                            LabelEn = "Eid holiday (closed)",
                            LabelAr = "إجازة العيد (مغلق)",
                            OpensAt = null,
                            ClosesAt = null,
                        });
                    Log.Add("2 special-hours periods (Ramadan hours, Eid closure)");
                    return;
                }
            }

            #endregion

            #region Memberships and payments

            private async Task AddPaymentsWithReferencesAsync(CancellationToken ct)
            {
                var existing = await db.Payments.CountAsync(p => p.Reference != null && p.Reference != "", ct);
                var needed = MinimumRows - existing;
                if (needed <= 0)
                    return;

                (PaymentMethod Method, string Prefix, string Note)[] templates =
                [
                    (PaymentMethod.InstaPay, "IPN-", "InstaPay transfer"),
                    (PaymentMethod.MobileWallet, "VC-", "Vodafone Cash"),
                    (PaymentMethod.BankTransfer, "BT-", "Bank transfer"),
                    (PaymentMethod.Card, "POS-", "Card at reception (POS)"),
                    (PaymentMethod.MobileWallet, "EC-", "Etisalat Cash"),
                ];

                var added = 0;
                for (var i = 0; i < needed; i++)
                {
                    var (method, prefix, note) = templates[i % templates.Length];
                    var plan = _plans[(i + 1) % _plans.Count];
                    var reference = NewReference(prefix);

                    // Half of them are new memberships (members who had none running), half are early renewals (queued).
                    var membership = i % 2 == 0
                        ? TryNewRunning(plan, now.AddDays(-(1 + i)), method, reference, note) ?? TryQueuedRenewal(plan, now.AddHours(-(2 + i * 3)), method, reference, note)
                        : TryQueuedRenewal(plan, now.AddHours(-(2 + i * 3)), method, reference, note) ?? TryNewRunning(plan, now.AddDays(-(1 + i)), method, reference, note);

                    membership ??= AddMembership(NewMember(now.AddDays(-(2 + i))), plan, now.AddDays(-(1 + i)), method, reference, note);
                    added++;
                }

                Log.Add($"{added} payments with references (InstaPay / mobile wallet / bank transfer / card POS), each with a new membership");
            }

            /// <summary>A membership that started at <paramref name="start"/> for a member who had nothing running then.</summary>
            private Membership? TryNewRunning(Plan plan, DateTime start, PaymentMethod method, string? reference, string? note,
                DateTime? mustBeCreatedBefore = null)
            {
                if (start.AddDays(plan.DurationDays) <= now)
                    return null;

                var joinedBy = mustBeCreatedBefore ?? start;
                var member = Candidates().FirstOrDefault(m => IsFree(m) && LastEnd(m) <= start && m.CreatedAt <= joinedBy);
                return member is null ? null : AddMembership(member, plan, start, method, reference, note);
            }

            /// <summary>A renewal paid at <paramref name="paidAt"/> that starts when the member's running membership ends.</summary>
            private Membership? TryQueuedRenewal(Plan plan, DateTime paidAt, PaymentMethod method, string? reference, string? note)
            {
                // Prefer members that are not "expiring soon", so that list stays full.
                var member = Candidates()
                    .Where(m => RunningNow(m) is { } r && CanQueue(m) && r.StartDate <= paidAt)
                    .OrderBy(m => RunningNow(m)!.EndDate <= now.AddDays(7) ? 1 : 0)
                    .FirstOrDefault();
                if (member is null)
                    return null;

                var running = RunningNow(member)!;
                return AddMembership(member, plan, running.EndDate, method, reference, note, paidAt);
            }

            private async Task AddPaymentRequestsAsync(CancellationToken ct)
            {
                if (await db.PaymentRequests.CountAsync(ct) >= MinimumRows)
                    return;

                var openRequestMembers = (await db.PaymentRequests
                    .Where(r => r.Status == PaymentRequestStatus.PendingReview || r.Status == PaymentRequestStatus.AwaitingPayment)
                    .Select(r => r.MemberId).ToListAsync(ct)).ToHashSet();

                var requests = new List<PaymentRequest>();
                var premium = _plans[^1];
                var mid = _plans[_plans.Count / 2];
                var basic = _plans[0];

                // The demo member: one rejected and one cancelled request. (An approved one would have to queue a renewal
                // after their running membership, and a queued renewal blocks new requests: the demo of sending a request
                // must keep working.)
                requests.Add(Request(demoMember, mid, PaymentMethod.BankTransfer, PaymentRequestStatus.Rejected, now.AddDays(-12),
                    NewReference("BT-"), "Transferred from my bank app.",
                    rejection: "We couldn't find this transfer in the gym's account. Please check the reference number and send a new request."));
                requests.Add(Request(demoMember, basic, PaymentMethod.InstaPay, PaymentRequestStatus.Cancelled, now.AddDays(-5),
                    NewReference("IPN-"), "Sent by mistake, I will pay at reception."));

                // Waiting for review (members that can still buy: nothing queued, no other open request).
                (PaymentMethod Method, string Prefix, string Note, Plan Plan)[] pending =
                [
                    (PaymentMethod.InstaPay, "IPN-", "حولت المبلغ النهارده الصبح على انستاباي.", mid),
                    (PaymentMethod.MobileWallet, "VC-", "Paid with Vodafone Cash, please activate it today.", basic),
                    (PaymentMethod.BankTransfer, "BT-", "Bank transfer, the receipt number is the reference.", premium),
                ];
                for (var i = 0; i < pending.Length; i++)
                {
                    var member = Candidates().FirstOrDefault(m => CanQueue(m) && !openRequestMembers.Contains(m.Id) && m.CreatedAt <= now.AddDays(-1));
                    if (member is null)
                        break;
                    _touched.Add(member);
                    var p = pending[i];
                    requests.Add(Request(member, p.Plan, p.Method, PaymentRequestStatus.PendingReview, now.AddHours(-(3 + i * 5)), NewReference(p.Prefix), p.Note));
                }

                // Approved: the approval created the membership + payment (same as PaymentRequestService.ApproveCoreAsync).
                (PaymentMethod Method, string Prefix, string Note, string PaymentNote, Plan Plan, int DaysAgo)[] approved =
                [
                    (PaymentMethod.MobileWallet, "EC-", "Etisalat Cash transfer.", "Etisalat Cash", basic, 4),
                    (PaymentMethod.InstaPay, "IPN-", "Paid by InstaPay.", "InstaPay transfer", mid, 2),
                ];
                foreach (var a in approved)
                {
                    var createdAt = now.AddDays(-a.DaysAgo);
                    var reviewedAt = createdAt.AddHours(3);
                    var reference = NewReference(a.Prefix);
                    var note = $"Self-service payment request ({a.PaymentNote})";

                    var membership = TryNewRunning(a.Plan, reviewedAt, a.Method, reference, note, mustBeCreatedBefore: createdAt)
                        ?? TryQueuedRenewal(a.Plan, reviewedAt, a.Method, reference, note);
                    if (membership is null)
                        continue;

                    var request = Request(membership.Member, a.Plan, a.Method, PaymentRequestStatus.Approved, createdAt, reference, a.Note);
                    request.Membership = membership;
                    request.Payment = membership.Payments.First();
                    requests.Add(request);
                }

                // Rejected (wrong amount).
                var rejectedMember = Candidates().FirstOrDefault(m => !openRequestMembers.Contains(m.Id) && m.CreatedAt <= now.AddDays(-9));
                if (rejectedMember is not null)
                {
                    _touched.Add(rejectedMember);
                    requests.Add(Request(rejectedMember, premium, PaymentMethod.InstaPay, PaymentRequestStatus.Rejected, now.AddDays(-8),
                        NewReference("IPN-"), "Paid the Premium plan.",
                        rejection: "The amount received was less than the plan price. Please pay the difference at reception."));
                }

                db.PaymentRequests.AddRange(requests);
                Log.Add($"{requests.Count} payment requests ({string.Join(", ", requests.GroupBy(r => r.Status).Select(g => $"{g.Count()} {g.Key}"))})");
            }

            private PaymentRequest Request(Member member, Plan plan, PaymentMethod method, PaymentRequestStatus status, DateTime createdAt,
                string reference, string memberNote, string? rejection = null)
            {
                var reviewed = status is PaymentRequestStatus.Approved or PaymentRequestStatus.Rejected;
                return new PaymentRequest
                {
                    Member = member,
                    PlanId = plan.Id,
                    PlanName = plan.Name,
                    PlanNameAr = plan.NameAr,
                    Amount = plan.Price,
                    Method = method,
                    Status = status,
                    Reference = reference,
                    MemberNote = memberNote,
                    ReviewedByUserId = reviewed ? adminId : null,
                    ReviewedAt = reviewed ? Min(createdAt.AddHours(3), now) : null,
                    RejectionReason = rejection,
                    CreatedAt = createdAt,
                };
            }

            private void AddFrozenMemberships()
            {
                var existing = _memberships.Values.SelectMany(l => l)
                    .Count(m => m.Status == MembershipStatus.Frozen && m.FrozenUntil > now && m.StartDate <= now && m.EndDate > now);
                var needed = MinimumRows - existing;
                if (needed <= 0)
                    return;

                string[] reasons = ["Travelling", "Injury recovery", "Exams", "Work trip", "Medical advice"];
                var plans = _plans.Where(p => p.DurationDays >= 30).DefaultIfEmpty(_plans[^1]).ToList();
                var minDays = Math.Max(1, _settings.MinFreezeDays);
                var maxDays = Math.Max(minDays, Math.Min(_settings.MaxFreezeDays, _settings.MaxTotalFreezeDays));

                for (var i = 0; i < needed; i++)
                {
                    var plan = plans[i % plans.Count];
                    var days = Math.Clamp(10 + i * 2, minDays, maxDays);
                    var start = now.AddDays(-(10 + i));
                    var freezeStart = now.AddDays(-Math.Min(1 + i % 3, Math.Min(days - 0.5, plan.DurationDays / 3.0)));

                    var member = Candidates().FirstOrDefault(m => IsFree(m) && LastEnd(m) <= start && m.CreatedAt <= start)
                        ?? NewMember(start.AddDays(-1));
                    var membership = AddMembership(member, plan, start, i % 2 == 0 ? PaymentMethod.Cash : PaymentMethod.Card, null, null);

                    // Same as MembershipService.FreezeAsync: the frozen days are added to the end date.
                    membership.Status = MembershipStatus.Frozen;
                    membership.FrozenUntil = freezeStart.AddDays(days);
                    membership.TotalFrozenDays = days;
                    membership.EndDate = membership.EndDate.AddDays(days);
                    membership.Freezes.Add(new MembershipFreeze
                    {
                        StartDate = freezeStart,
                        EndDate = freezeStart.AddDays(days),
                        Days = days,
                        Reason = reasons[i % reasons.Length],
                        CreatedAt = freezeStart,
                    });
                }

                Log.Add($"{needed} frozen memberships");
            }

            private void AddExpiringSoonMemberships()
            {
                var needed = MinimumRows - _memberships.Count(kv => kv.Value.Any(m => IsExpiringSoon(kv.Value, m)));
                if (needed <= 0)
                    return;

                // The shortest plan longer than a week, so it started in the past and ends within 7 days.
                var plan = _plans.Where(p => p.DurationDays > 8).OrderBy(p => p.DurationDays).FirstOrDefault();
                if (plan is null)
                    return;

                for (var i = 0; i < needed; i++)
                {
                    var end = now.AddDays(1 + i).AddHours(3 + i);
                    var start = end.AddDays(-plan.DurationDays);
                    var member = Candidates().FirstOrDefault(m => IsFree(m) && LastEnd(m) <= start && m.CreatedAt <= start)
                        ?? NewMember(start.AddDays(-1));
                    AddMembership(member, plan, start, i % 2 == 0 ? PaymentMethod.Card : PaymentMethod.Cash, null, null);
                }

                Log.Add($"{needed} memberships expiring within 7 days");
            }

            /// <summary>Same rule as MembershipService.ExpiringSoon: started, ends within 7 days, nothing renewed after it.</summary>
            private bool IsExpiringSoon(List<Membership> all, Membership m)
                => m.Status != MembershipStatus.Cancelled && m.StartDate <= now && m.EndDate > now && m.EndDate <= now.AddDays(7)
                   && !all.Any(r => r != m && r.Status != MembershipStatus.Cancelled && r.StartDate >= m.EndDate);

            private Membership AddMembership(Member member, Plan plan, DateTime start, PaymentMethod method, string? reference, string? note,
                DateTime? paidAt = null)
            {
                var paid = paidAt ?? start;
                var hadAny = _memberships[member].Any(m => m.Status != MembershipStatus.Cancelled);
                var membership = new Membership
                {
                    Member = member,
                    PlanId = plan.Id,
                    PlanName = plan.Name,
                    PlanNameAr = plan.NameAr,
                    PricePaid = plan.Price,
                    DurationDays = plan.DurationDays,
                    StartDate = start,
                    EndDate = start.AddDays(plan.DurationDays),
                    Status = MembershipStatus.Active,
                    CreatedAt = paid,
                };
                membership.Payments.Add(new Payment
                {
                    Amount = plan.Price,
                    Method = method,
                    Type = hadAny ? PaymentType.Renewal : PaymentType.Purchase,
                    PaidAt = paid,
                    ReceivedByUserId = adminId,
                    Reference = reference,
                    Notes = note,
                    CreatedAt = paid,
                });

                db.Memberships.Add(membership);
                _memberships[member].Add(membership);
                _touched.Add(member);
                return membership;
            }

            /// <summary>Demo members (never the demo login) that didn't get an extra yet, in a stable order.</summary>
            private IEnumerable<Member> Candidates()
                => _members.Where(m => m != demoMember && !_touched.Contains(m) && m.Email.EndsWith("@" + DemoDataSeeding.EmailDomain, StringComparison.OrdinalIgnoreCase));

            private IEnumerable<Membership> Live(Member member) => _memberships[member].Where(m => m.Status != MembershipStatus.Cancelled);

            private bool IsFree(Member member) => !Live(member).Any(m => m.EndDate > now);

            private DateTime LastEnd(Member member) => Live(member).Select(m => m.EndDate).DefaultIfEmpty(DateTime.MinValue).Max();

            private Membership? RunningNow(Member member) => Live(member).FirstOrDefault(m => m.StartDate <= now && m.EndDate > now);

            /// <summary>Like MembershipPurchase.TimingAsync: a membership can be bought unless a renewal is already queued (and not frozen now).</summary>
            private bool CanQueue(Member member)
                => !Live(member).Any(m => m.StartDate > now) && RunningNow(member) is not { Status: MembershipStatus.Frozen };

            /// <summary>The membership that lets the member in (or book) at this moment.</summary>
            private Membership? Covering(Member member, DateTime time)
                => _memberships[member].FirstOrDefault(m =>
                    m.StartDate <= time && time < m.EndDate
                    && !(m.CancelledAt is { } cancelledAt && cancelledAt <= time)
                    && m.Status != MembershipStatus.Cancelled
                    && !(m.Status == MembershipStatus.Frozen && m.FrozenUntil > time)
                    && !m.Freezes.Any(f => f.StartDate <= time && time < (f.EndedEarlyAt ?? f.EndDate)));

            #endregion

            #region Schedule

            /// <summary>At least 3 classes on each of the next 7 days (tomorrow .. a week from today), plus a few bookings.</summary>
            private void AddUpcomingClasses()
            {
                var added = 0;
                var bookings = 0;

                for (var d = 1; d <= ScheduleDays; d++)
                {
                    var day = _today.AddDays(d);
                    var scheduled = _sessions.Count(s => s.Status == SessionStatus.Scheduled && LocalDay(s.StartDate) == day);

                    for (var n = scheduled; n < MinimumClassesPerDay; n++)
                    {
                        var session = NewSession(day, SessionStatus.Scheduled, null);
                        if (session is null)
                            break;
                        added++;
                        bookings += AddBookings(session);
                    }
                }

                if (added > 0)
                    Log.Add($"{added} upcoming classes over the next {ScheduleDays} days with {bookings} bookings");
            }

            private async Task AddCancelledClassesAsync(CancellationToken ct)
            {
                // (Cancelled classes of the base demo data have no reason: add a couple that explain why.)
                if (await db.Sessions.AnyAsync(s => s.Status == SessionStatus.Cancelled && s.StartDate > now && s.CancelReason != null, ct))
                    return;

                (int Day, string Reason)[] cancelled = [(2, "The trainer is unwell."), (4, "Studio maintenance.")];
                var added = cancelled.Count(c => NewSession(_today.AddDays(c.Day), SessionStatus.Cancelled, c.Reason) is not null);

                if (added > 0)
                    Log.Add($"{added} cancelled upcoming classes");
            }

            /// <summary>A class in a free slot of the day (inside the opening hours) with a trainer who has no other class then.</summary>
            private Session? NewSession(DateOnly day, SessionStatus status, string? cancelReason)
            {
                var (opens, closes) = HoursOf(day);
                if (opens is null || closes is null || _trainers.Count == 0)
                    return null;

                (int Hour, int Minute)[] slots = [(18, 0), (7, 0), (17, 0), (10, 0), (19, 30), (16, 0), (9, 0), (21, 0), (12, 0), (15, 0)];
                var daySessions = _sessions.Where(s => LocalDay(s.StartDate) == day).ToList();

                foreach (var (hour, minute) in slots)
                {
                    var local = new TimeOnly(hour, minute);
                    if (local < opens || local.AddMinutes(_sessionMinutes) > closes || local.AddMinutes(_sessionMinutes) < local)
                        continue;

                    var start = Utc(day, hour, minute);
                    var end = start.AddMinutes(_sessionMinutes);
                    if (start <= now || daySessions.Any(s => s.StartDate == start))
                        continue;

                    // The trainer with the fewest classes that day who is free in this slot.
                    var trainer = _trainers
                        .Where(t => !_sessions.Any(s => s.TrainerId == t.Id && s.Status == SessionStatus.Scheduled && s.StartDate < end && start < s.EndDate))
                        .OrderBy(t => daySessions.Count(s => s.TrainerId == t.Id))
                        .ThenBy(_ => _random.Next())
                        .FirstOrDefault();
                    if (trainer is null)
                        continue;

                    var names = ClassNames.GetValueOrDefault(trainer.Category.Name, ["Group Training"]);
                    var description = names[_random.Next(names.Length)];

                    var session = new Session
                    {
                        Description = description,
                        DescriptionAr = ClassNamesAr.GetValueOrDefault(description),
                        Capacity = Math.Min(_maxCapacity, _random.Next(12, 21)),
                        StartDate = start,
                        EndDate = end,
                        Status = status,
                        CancelReason = cancelReason,
                        TrainerId = trainer.Id,
                        CategoryId = trainer.CategoryId, // a session's category is always its trainer's speciality
                        CreatedAt = now,
                    };
                    db.Sessions.Add(session);
                    _sessions.Add(session);
                    return session;
                }

                return null;
            }

            private int AddBookings(Session session)
            {
                var wanted = Math.Min(session.Capacity, _random.Next(2, 7));
                var members = _members
                    .Where(m => m != demoMember && Covering(m, session.StartDate) is not null)
                    .OrderBy(_ => _random.Next())
                    .Take(wanted)
                    .ToList();

                foreach (var member in members)
                {
                    db.Bookings.Add(new Booking
                    {
                        Member = member,
                        Session = session,
                        Status = BookingStatus.Booked,
                        CreatedAt = now.AddHours(-_random.Next(1, 48)),
                    });
                }
                return members.Count;
            }

            /// <summary>The gym's hours that day: special hours win over the weekly hours; no rows at all = 06:00–23:00.</summary>
            private (TimeOnly? Opens, TimeOnly? Closes) HoursOf(DateOnly day)
            {
                var special = _specialHours.Concat(db.SpecialHours.Local).FirstOrDefault(s => s.StartDate <= day && day <= s.EndDate);
                if (special is not null)
                    return (special.OpensAt, special.ClosesAt);

                if (_openingHours.Count == 0)
                    return (new TimeOnly(6, 0), new TimeOnly(23, 0));

                var row = _openingHours.FirstOrDefault(h => h.Day == day.DayOfWeek);
                return row is null ? (null, null) : (row.OpensAt, row.ClosesAt);
            }

            #endregion

            #region Check-ins

            /// <summary>Visits on ~3 days a week over the last 4 weeks, so the week streak and "visits this month" look good.</summary>
            private void AddDemoMemberVisits()
            {
                var since = _today.AddDays(-28);
                var visits = _checkIns.Count(c => c.MemberId == demoMember.Id && c.Result == CheckInResult.Allowed && c.Day >= since);
                if (visits >= 8)
                    return;

                int[] daysAgo = [1, 3, 5, 8, 10, 12, 15, 17, 19, 22, 24, 26];
                var added = 0;
                foreach (var ago in daysAgo)
                {
                    var day = _today.AddDays(-ago);
                    var time = Utc(day, ago % 2 == 0 ? 7 : 18, 10 + ago);
                    var membership = Covering(demoMember, time);
                    if (membership is null || time < demoMember.CreatedAt || HasAllowed(demoMember.Id, day))
                        continue;

                    AddCheckIn(demoMember, time, membership, null);
                    added++;
                }

                if (added > 0)
                    Log.Add($"{added} visits for the demo member");
            }

            /// <summary>Today: allowed scans and refused ones (frozen, expired, scanned twice); this week: a few more refused scans.</summary>
            private void AddTodaysCheckIns()
            {
                // Runs when today looks empty, or when no refused scan is shown today (the base data rarely has one).
                var todayCount = _checkIns.Count(c => c.Day == _today);
                if (todayCount >= MinimumRows && _checkIns.Any(c => c.Day == _today && c.Result == CheckInResult.Denied))
                    return;

                var opens = HoursOf(_today).Opens ?? new TimeOnly(6, 0);
                var windowStart = Utc(_today, opens.Hour, opens.Minute);
                if (windowStart >= now.AddMinutes(-30))
                    windowStart = Max(Utc(_today, 0, 1), now.AddHours(-1));
                var span = now.AddMinutes(-3) - windowStart;
                DateTime At(double fraction) => windowStart + span * fraction;

                var added = 0;
                var denied = 0;

                // Allowed: members with a running (not frozen) membership who didn't come in yet today.
                var allowed = _members
                    .Where(m => !HasAllowed(m.Id, _today) && Covering(m, At(0.1)) is not null && Covering(m, now) is not null && m.CreatedAt <= At(0.1))
                    .OrderBy(m => m == demoMember ? 1 : 0).ThenBy(_ => _random.Next())
                    .Take(Math.Max(1, MinimumRows - todayCount))
                    .ToList();
                for (var i = 0; i < allowed.Count; i++)
                {
                    var time = At(0.1 + 0.15 * i);
                    AddCheckIn(allowed[i], time, Covering(allowed[i], time), null);
                    added++;
                }

                // Scanned twice: the second scan is refused.
                if (allowed.Count > 0)
                {
                    var first = _checkIns.Last(c => c.Member == allowed[0]);
                    AddCheckIn(allowed[0], Min(first.CheckedInAt.AddMinutes(2), now), first.Membership, CheckInDenyReason.AlreadyCheckedInToday);
                    denied++;
                }

                // Frozen right now.
                var frozen = _members.Select(m => (Member: m, Membership: Live(m).FirstOrDefault(x => x.Status == MembershipStatus.Frozen && x.FrozenUntil > now && x.StartDate <= now)))
                    .FirstOrDefault(x => x.Membership is not null && x.Member != demoMember);
                if (frozen.Membership is not null)
                {
                    AddCheckIn(frozen.Member, At(0.5), frozen.Membership, CheckInDenyReason.MembershipFrozen);
                    denied++;
                }

                // Expired (nothing running, nothing queued).
                var expired = ExpiredMembers(now).FirstOrDefault();
                if (expired.Member is not null)
                {
                    AddCheckIn(expired.Member, At(0.7), expired.Membership, CheckInDenyReason.MembershipExpired);
                    denied++;
                }

                // Earlier this week: one refused scan per day (expired, scanned twice, or never bought a membership).
                var noMembership = _members.Where(m => m != demoMember && !_memberships[m].Any()).ToList();
                for (var ago = 1; ago <= 5; ago++)
                {
                    var day = _today.AddDays(-ago);
                    var time = Utc(day, 9 + ago * 2, 15);
                    switch (ago % 3)
                    {
                        case 0 when noMembership.FirstOrDefault(m => m.CreatedAt <= time) is { } nobody:
                            AddCheckIn(nobody, time, null, CheckInDenyReason.NoMembership);
                            denied++;
                            break;
                        case 1 when _checkIns.FirstOrDefault(c => c.Day == day && c.Result == CheckInResult.Allowed) is { } visit:
                            AddCheckIn(visit.MemberId, visit.Member, visit.CheckedInAt.AddMinutes(3), visit.MembershipId, visit.Membership,
                                CheckInDenyReason.AlreadyCheckedInToday);
                            denied++;
                            break;
                        default:
                            var gone = ExpiredMembers(time).Skip(ago).FirstOrDefault();
                            if (gone.Member is not null)
                            {
                                AddCheckIn(gone.Member, time, gone.Membership, CheckInDenyReason.MembershipExpired);
                                denied++;
                            }
                            break;
                    }
                }

                if (added + denied > 0)
                    Log.Add($"{added} allowed and {denied} refused check-ins (today and this week)");
            }

            /// <summary>Members whose last membership ended in the last 3 weeks before <paramref name="time"/>, with nothing running or queued.</summary>
            private IEnumerable<(Member Member, Membership Membership)> ExpiredMembers(DateTime time)
                => _members
                    .Where(m => m != demoMember && !Live(m).Any(x => x.EndDate > time) && m.CreatedAt <= time)
                    .Select(m => (Member: m, Membership: Live(m).Where(x => x.EndDate <= time && x.EndDate > time.AddDays(-21)).OrderBy(x => x.EndDate).LastOrDefault()))
                    .Where(x => x.Membership is not null)
                    .Select(x => (x.Member, x.Membership!));

            private bool HasAllowed(int memberId, DateOnly day)
                => memberId != 0 && _checkIns.Any(c => c.MemberId == memberId && c.Day == day && c.Result == CheckInResult.Allowed);

            private void AddCheckIn(Member member, DateTime time, Membership? membership, CheckInDenyReason? denyReason)
                => AddCheckIn(member.Id, member, time, membership?.Id ?? 0, membership, denyReason);

            private void AddCheckIn(int memberId, Member? member, DateTime time, int? membershipId, Membership? membership, CheckInDenyReason? denyReason)
            {
                var checkIn = new CheckIn
                {
                    MemberId = memberId,
                    CheckedInAt = time,
                    Day = LocalDay(time),
                    Result = denyReason is null ? CheckInResult.Allowed : CheckInResult.Denied,
                    DenyReason = denyReason,
                    CheckedByUserId = adminId,
                    CreatedAt = time,
                };

                // Tracked members/memberships are linked by navigation (new ones have no id yet); the others by id.
                if (member is not null && db.Entry(member).State != EntityState.Detached)
                    checkIn.Member = member;
                if (membership is not null && db.Entry(membership).State != EntityState.Detached)
                    checkIn.Membership = membership;
                else if (membershipId is > 0)
                    checkIn.MembershipId = membershipId;

                db.CheckIns.Add(checkIn);
                _checkIns.Add(checkIn);
            }

            #endregion

            #region Helpers

            private Member NewMember(DateTime createdAt)
            {
                Gender gender;
                string name;
                do
                {
                    gender = _random.Next(2) == 0 ? Gender.Male : Gender.Female;
                    var first = gender == Gender.Male ? MaleNames[_random.Next(MaleNames.Length)] : FemaleNames[_random.Next(FemaleNames.Length)];
                    name = $"{first} {LastNames[_random.Next(LastNames.Length)]}";
                } while (!_names.Add(name));

                var slug = name.ToLowerInvariant().Replace(' ', '.');
                var email = $"{slug}.x@{DemoDataSeeding.EmailDomain}";
                for (var n = 2; !_emails.Add(email); n++)
                    email = $"{slug}.x{n}@{DemoDataSeeding.EmailDomain}";

                string[] prefixes = ["010", "011", "012", "015"];
                string phone;
                do
                    phone = prefixes[_random.Next(prefixes.Length)] + _random.Next(10_000_000, 100_000_000);
                while (!_phones.Add(phone));

                var (city, street) = Streets[_random.Next(Streets.Length)];
                var member = new Member
                {
                    Name = name,
                    Email = email,
                    Phone = phone,
                    Gender = gender,
                    DateOfBirth = new DateOnly(1985, 1, 1).AddDays(_random.Next(0, 7000)),
                    Address = new Address { BuildingNumber = _random.Next(1, 121), Street = street, City = city },
                    CreatedAt = createdAt,
                    // CheckInToken is left empty: the database default generates a random code.
                };

                db.Members.Add(member);
                _members.Add(member);
                _memberships[member] = [];
                return member;
            }

            private string NewReference(string prefix) => prefix + _random.NextInt64(1_000_000_000, 10_000_000_000);

            /// <summary>A gym-local date and time converted to UTC (the database stores UTC).</summary>
            private DateTime Utc(DateOnly day, int hour, int minute = 0)
                => TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(new TimeOnly(hour, minute)), zone);

            private DateOnly LocalDay(DateTime utc)
                => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone));

            private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
            private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;

            #endregion
        }
    }
}
