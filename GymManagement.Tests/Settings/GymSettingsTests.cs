using GymManagement.Tests.Infrastructure;
using GymManagementBLL.DTOs.Settings;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Identity;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.Settings
{
    /// <summary>
    /// The admin "Gym settings" page (GET/PUT /api/settings/gym, PUT /api/settings/hours, PUT /api/settings/rules).
    /// There is only one settings row, so every test puts the seeded values back at the end (other tests read them too).
    /// </summary>
    [Collection(ApiCollection.Name)]
    public sealed class GymSettingsTests(ApiFactory factory) : IAsyncLifetime
    {
        private const string Url = "/api/settings/gym";
        private const string HoursUrl = "/api/settings/hours";
        private const string RulesUrl = "/api/settings/rules";

        /// <summary>The values the AddGymSettings migration inserts.</summary>
        internal static readonly UpdateGymSettingsRequest Seed = new(
            GymName: "Power Fitness",
            Phone: "+20 100 555 0199",
            WhatsApp: "+20 100 555 0199",
            Email: "hello@powerfitness.eg",
            Address: "12 Abbas El Akkad St, Nasr City, Cairo",
            MapUrl: "https://maps.google.com/?q=Abbas+El+Akkad+Nasr+City+Cairo",
            FacebookUrl: null,
            InstagramUrl: null);

        /// <summary>The hours the migration copied from the old columns: Saturday–Thursday 06–23, Friday 14–22.</summary>
        internal static readonly IReadOnlyList<OpeningHoursDto> SeedWeek =
        [
            new(DayOfWeek.Saturday, new TimeOnly(6, 0), new TimeOnly(23, 0)),
            new(DayOfWeek.Sunday, new TimeOnly(6, 0), new TimeOnly(23, 0)),
            new(DayOfWeek.Monday, new TimeOnly(6, 0), new TimeOnly(23, 0)),
            new(DayOfWeek.Tuesday, new TimeOnly(6, 0), new TimeOnly(23, 0)),
            new(DayOfWeek.Wednesday, new TimeOnly(6, 0), new TimeOnly(23, 0)),
            new(DayOfWeek.Thursday, new TimeOnly(6, 0), new TimeOnly(23, 0)),
            new(DayOfWeek.Friday, new TimeOnly(14, 0), new TimeOnly(22, 0)),
        ];

        /// <summary>The old appsettings values (SessionRules / MembershipRules), now the database defaults.</summary>
        internal static readonly BusinessRulesDto SeedRules = new(25, 30, 240, 2, 3, 30, 30);

        private HttpClient _admin = null!;

        public async Task InitializeAsync() => _admin = await factory.CreateClientForRoleAsync(AppRoles.Admin);

        public async Task DisposeAsync()
        {
            Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync(Url, Seed, Json)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync(HoursUrl, new UpdateOpeningHoursRequest(SeedWeek, []), Json)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync(RulesUrl, SeedRules, Json)).StatusCode);
        }

        private Task<HttpResponseMessage> PutAsync(UpdateGymSettingsRequest request) => _admin.PutAsJsonAsync(Url, request, Json);

        private Task<HttpResponseMessage> PutHoursAsync(IReadOnlyList<OpeningHoursDto> week, IReadOnlyList<SpecialHoursDto>? special = null)
            => _admin.PutAsJsonAsync(HoursUrl, new UpdateOpeningHoursRequest(week, special ?? []), Json);

        private static List<OpeningHoursDto> WeekWith(DayOfWeek day, TimeOnly? opens, TimeOnly? closes)
            => SeedWeek.Select(d => d.Day == day ? d with { OpensAt = opens, ClosesAt = closes } : d).ToList();

        /// <summary>Asserts a 400 "Validation.Failed" whose errors mention <paramref name="field"/>.</summary>
        private static async Task AssertFieldErrorAsync(HttpResponseMessage response, string field)
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Validation.Failed", problem.GetProperty("code").GetString());
            Assert.True(problem.GetProperty("errors").EnumerateObject().Any(e => e.Name.StartsWith(field, StringComparison.Ordinal)),
                $"Expected an error for '{field}': {problem}");
        }

        #region Read

        /// <summary>The values the AddGymSettings migration inserts (UnifyGymAddress kept the English address).</summary>
        [Fact]
        public async Task Migration_SeedsTheSingleRow_WithTheOldRulesAsDefaults()
        {
            await factory.WithDbAsync(async db =>
            {
                var rows = await db.GymSettings.ToListAsync();

                var settings = Assert.Single(rows);
                Assert.Equal(GymSettings.SingletonId, settings.Id);
                Assert.Equal("Power Fitness", settings.GymName);
                Assert.Equal(Seed.Address, settings.Address);
                Assert.Equal(25, settings.MaxSessionCapacity);
                Assert.Equal(2, settings.CancellationDeadlineHours);
                Assert.Equal(30, settings.MaxTotalFreezeDays);
            });
        }

        [Fact]
        public async Task Migration_CopiesTheOldHours_IntoOneRowPerDay()
        {
            await factory.WithDbAsync(async db =>
            {
                var days = await db.OpeningHours.ToListAsync();

                Assert.Equal(7, days.Count);
                Assert.Equal(7, days.Select(d => d.Day).Distinct().Count());
                var friday = days.Single(d => d.Day == DayOfWeek.Friday);
                Assert.Equal(new TimeOnly(14, 0), friday.OpensAt);
                Assert.Equal(new TimeOnly(22, 0), friday.ClosesAt);
                Assert.All(days.Where(d => d.Day != DayOfWeek.Friday), d =>
                {
                    Assert.Equal(new TimeOnly(6, 0), d.OpensAt);
                    Assert.Equal(new TimeOnly(23, 0), d.ClosesAt);
                });
            });
        }

        [Fact]
        public async Task SecondRow_IsRejectedByTheDatabase()
        {
            // CK_GymSettings_SingleRow: only Id = 1 is allowed.
            await factory.WithDbAsync(async db =>
            {
                db.GymSettings.Add(new GymSettings
                {
                    Id = 2,
                    GymName = "Another gym",
                    Phone = "0225551234",
                    Email = "other@gym.com",
                    Address = "Somewhere",
                });

                await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            });
        }

        [Fact]
        public async Task Get_AsAdmin_ReturnsTheSettings_HoursAndRules()
        {
            var response = await _admin.GetAsync(Url);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var settings = await response.ReadAsAsync<GymSettingsResponse>();
            Assert.Equal(Seed.GymName, settings.GymName);
            Assert.Equal(Seed.Address, settings.Address);
            Assert.Equal("Africa/Cairo", settings.TimeZoneId);
            Assert.Equal(SeedWeek, settings.OpeningHours);
            Assert.Equal(DayOfWeek.Saturday, settings.OpeningHours[0].Day);
            Assert.Empty(settings.SpecialHours);
            Assert.Equal(SeedRules, settings.Rules);
        }

        [Fact]
        public async Task PublicRules_AreAnonymous_AndMatchTheSettings()
        {
            var rules = await factory.CreateHttpsClient().GetFromJsonAsync<BusinessRulesDto>("/api/public/rules", Json);

            Assert.Equal(SeedRules, rules);
        }

        #endregion

        #region Update: identity, marketing, brand

        [Fact]
        public async Task Put_AsAdmin_SavesEverything_AndSetsUpdatedAt()
        {
            var request = Seed with
            {
                GymName = TestData.UniqueName("Gym"),
                Phone = "02-2555-1234",
                WhatsApp = "+201005550100",
                Email = "info@newgym.eg",
                Address = "5 Tahrir Sq, Cairo",
                FacebookUrl = "https://facebook.com/newgym",
                InstagramUrl = "https://instagram.com/newgym",
                TaglineEn = "Train with us",
                TaglineAr = "تمرّن معنا",
                HeroTitleEn = "Stronger every week",
                HeroTitleAr = "أقوى كل أسبوع",
                HeroSubtitleEn = "Classes and coaching for every level.",
                HeroSubtitleAr = "حصص وتدريب لكل المستويات.",
                AboutEn = "A neighbourhood gym.",
                AboutAr = "جيم في حيّك.",
                BrandColor = "#0f766e",
            };

            var response = await PutAsync(request);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var saved = await response.ReadAsAsync<GymSettingsResponse>();
            Assert.Equal(request.GymName, saved.GymName);
            Assert.Equal(request.Phone, saved.Phone);
            Assert.Equal(request.WhatsApp, saved.WhatsApp);
            Assert.Equal(request.Email, saved.Email);
            Assert.Equal(request.Address, saved.Address);
            Assert.Equal(request.FacebookUrl, saved.FacebookUrl);
            Assert.Equal(request.InstagramUrl, saved.InstagramUrl);
            Assert.Equal(request.TaglineAr, saved.TaglineAr);
            Assert.Equal(request.HeroTitleEn, saved.HeroTitleEn);
            Assert.Equal(request.HeroSubtitleAr, saved.HeroSubtitleAr);
            Assert.Equal(request.AboutEn, saved.AboutEn);

            // Saved upper-case, so the website and emails always get the same text.
            Assert.Equal("#0F766E", saved.BrandColor);

            // UpdatedAt is filled by the DbContext (UTC, now).
            Assert.NotNull(saved.UpdatedAt);
            Assert.Equal(DateTimeKind.Utc, saved.UpdatedAt.Value.Kind);
            Assert.True(Math.Abs((DateTime.UtcNow - saved.UpdatedAt.Value).TotalMinutes) < 1);

            // The public website shows the new values at once.
            var publicGym = await factory.CreateHttpsClient().GetFromJsonAsync<GymSettingsResponse>("/api/public/gym", Json);
            Assert.Equal(JsonSerializer.Serialize(saved, Json), JsonSerializer.Serialize(publicGym, Json));
        }

        [Fact]
        public async Task Put_ArabicAddress_IsStoredExactlyAsTyped()
        {
            // One address in any language (here Arabic mixed with a number), never translated or duplicated.
            const string arabic = "5 ميدان التحرير، القاهرة";

            var response = await PutAsync(Seed with { Address = arabic });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(arabic, (await response.ReadAsAsync<GymSettingsResponse>()).Address);

            // nvarchar column: the Arabic letters are not saved as "????".
            await factory.WithDbAsync(async db =>
                Assert.Equal(arabic, (await db.GymSettings.SingleAsync()).Address));
        }

        [Fact]
        public async Task Put_TrimsTexts_AndEmptyOptionalTextsBecomeNull()
        {
            var request = Seed with
            {
                GymName = "  Power Fitness Plus  ",
                Email = " hello@powerfitness.eg ",
                WhatsApp = "   ",
                MapUrl = "",
                FacebookUrl = "  ",
                InstagramUrl = "  https://instagram.com/powerfitness  ",
                TaglineEn = "   ",
                HeroTitleAr = "  عنوان  ",
                BrandColor = " ",
            };

            var response = await PutAsync(request);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var saved = await response.ReadAsAsync<GymSettingsResponse>();
            Assert.Equal("Power Fitness Plus", saved.GymName);
            Assert.Equal("hello@powerfitness.eg", saved.Email);
            Assert.Null(saved.WhatsApp);
            Assert.Null(saved.MapUrl);
            Assert.Null(saved.FacebookUrl);
            Assert.Null(saved.TaglineEn);
            Assert.Null(saved.BrandColor);
            Assert.Equal("عنوان", saved.HeroTitleAr);
            Assert.Equal("https://instagram.com/powerfitness", saved.InstagramUrl);

            // Stored as NULL in the database, not as an empty string.
            await factory.WithDbAsync(async db =>
            {
                var row = await db.GymSettings.SingleAsync();
                Assert.Null(row.WhatsApp);
                Assert.Null(row.MapUrl);
                Assert.Null(row.FacebookUrl);
                Assert.Null(row.TaglineEn);
            });
        }

        [Theory]
        [InlineData("bad-email", "email")]
        [InlineData("missing-email", "email")]
        [InlineData("missing-name", "gymName")]
        [InlineData("missing-address", "address")]
        [InlineData("bad-phone", "phone")]
        [InlineData("short-phone", "phone")]
        [InlineData("bad-whatsapp", "whatsApp")]
        [InlineData("http-map-url", "mapUrl")]
        [InlineData("relative-facebook-url", "facebookUrl")]
        [InlineData("javascript-instagram-url", "instagramUrl")]
        [InlineData("long-tagline", "taglineEn")]
        [InlineData("long-about", "aboutAr")]
        [InlineData("named-colour", "brandColor")]
        [InlineData("short-hex-colour", "brandColor")]
        [InlineData("css-injection-colour", "brandColor")]
        public async Task Put_InvalidValue_Returns400_WithTheField(string invalidCase, string field)
        {
            var request = invalidCase switch
            {
                "bad-email" => Seed with { Email = "not-an-email" },
                "missing-email" => Seed with { Email = "  " },
                "missing-name" => Seed with { GymName = "" },
                "missing-address" => Seed with { Address = "   " },
                "bad-phone" => Seed with { Phone = "call us" },
                "short-phone" => Seed with { Phone = "12345" },
                "bad-whatsapp" => Seed with { WhatsApp = "wa.me/2010" },
                "http-map-url" => Seed with { MapUrl = "http://maps.google.com/?q=gym" },
                "relative-facebook-url" => Seed with { FacebookUrl = "/powerfitness" },
                "javascript-instagram-url" => Seed with { InstagramUrl = "javascript:alert(1)" },
                "long-tagline" => Seed with { TaglineEn = new string('a', 121) },
                "long-about" => Seed with { AboutAr = new string('ب', 1001) },
                "named-colour" => Seed with { BrandColor = "red" },
                "short-hex-colour" => Seed with { BrandColor = "#fff" },
                "css-injection-colour" => Seed with { BrandColor = "#000000;}body{display:none" },
                _ => throw new ArgumentOutOfRangeException(nameof(invalidCase)),
            };

            var response = await PutAsync(request);

            await AssertFieldErrorAsync(response, field);
        }

        [Fact]
        public async Task Put_Invalid_DoesNotChangeAnything()
        {
            var before = await _admin.GetStringAsync(Url);

            await PutAsync(Seed with { GymName = TestData.UniqueName("Gym"), Email = "broken" });

            var after = await _admin.GetStringAsync(Url);
            Assert.Equal(before, after);
        }

        #endregion

        #region Update: opening hours

        [Fact]
        public async Task PutHours_SavesEachDay_AndClosedDays()
        {
            var week = WeekWith(DayOfWeek.Friday, null, null);
            week[1] = week[1] with { OpensAt = new TimeOnly(8, 0), ClosesAt = new TimeOnly(20, 30) }; // Sunday

            var response = await PutHoursAsync(week);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var saved = await response.ReadAsAsync<GymSettingsResponse>();
            Assert.Equal(week, saved.OpeningHours);
            var friday = saved.OpeningHours.Single(d => d.Day == DayOfWeek.Friday);
            Assert.Null(friday.OpensAt);
            Assert.Null(friday.ClosesAt);

            await factory.WithDbAsync(async db =>
                Assert.Equal(7, await db.OpeningHours.CountAsync()));
        }

        [Fact]
        public async Task PutHours_SpecialHours_AreSaved_AndPublicOnlyShowsThoseNotEnded()
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            SpecialHoursDto ramadan = new(today.AddDays(5), today.AddDays(34), "Ramadan", "رمضان", new TimeOnly(12, 0), new TimeOnly(18, 0));
            SpecialHoursDto past = new(today.AddDays(-20), today.AddDays(-10), "Old holiday", null, null, null);

            var response = await PutHoursAsync(SeedWeek, [ramadan, past]);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var saved = await response.ReadAsAsync<GymSettingsResponse>();

            // The admin sees everything, oldest first.
            Assert.Equal([past, ramadan], saved.SpecialHours);

            // The website only gets what still matters.
            var publicGym = await factory.CreateHttpsClient().GetFromJsonAsync<GymSettingsResponse>("/api/public/gym", Json);
            Assert.Equal([ramadan], publicGym!.SpecialHours);

            // Saving again replaces the list (no duplicates).
            await PutHoursAsync(SeedWeek, [ramadan]);
            await factory.WithDbAsync(async db => Assert.Equal(1, await db.SpecialHours.CountAsync()));
        }

        [Theory]
        [InlineData("six-days", "openingHours")]
        [InlineData("duplicate-day", "openingHours")]
        [InlineData("close-before-open", "openingHours")]
        [InlineData("only-open-time", "openingHours")]
        [InlineData("special-end-before-start", "specialHours")]
        [InlineData("special-only-close-time", "specialHours")]
        [InlineData("special-overlap", "specialHours")]
        [InlineData("special-too-long", "specialHours")]
        [InlineData("special-long-label", "specialHours")]
        public async Task PutHours_Invalid_Returns400(string invalidCase, string field)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var week = SeedWeek.ToList();
            List<SpecialHoursDto> special = [];

            switch (invalidCase)
            {
                case "six-days": week.RemoveAt(6); break;
                case "duplicate-day": week[6] = week[6] with { Day = DayOfWeek.Saturday }; break;
                case "close-before-open": week = WeekWith(DayOfWeek.Monday, new TimeOnly(18, 0), new TimeOnly(9, 0)); break;
                case "only-open-time": week = WeekWith(DayOfWeek.Monday, new TimeOnly(9, 0), null); break;
                case "special-end-before-start": special.Add(new(today.AddDays(5), today.AddDays(2), "x", null, null, null)); break;
                case "special-only-close-time": special.Add(new(today, today.AddDays(2), "x", null, null, new TimeOnly(18, 0))); break;
                case "special-overlap":
                    special.Add(new(today, today.AddDays(10), "a", null, null, null));
                    special.Add(new(today.AddDays(10), today.AddDays(12), "b", null, null, null));
                    break;
                case "special-too-long": special.Add(new(today, today.AddDays(100), "x", null, null, null)); break;
                case "special-long-label": special.Add(new(today, today.AddDays(1), new string('x', 61), null, null, null)); break;
            }

            var response = await PutHoursAsync(week, special);

            await AssertFieldErrorAsync(response, field);
        }

        #endregion

        #region Update: business rules

        [Fact]
        public async Task PutRules_SavesThem_AndThePublicRulesChangeAtOnce()
        {
            var rules = new BusinessRulesDto(20, 45, 120, 6, 5, 20, 40);

            var response = await _admin.PutAsJsonAsync(RulesUrl, rules, Json);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(rules, (await response.ReadAsAsync<GymSettingsResponse>()).Rules);

            // The cache was cleared: the next read already has the new values.
            var publicRules = await factory.CreateHttpsClient().GetFromJsonAsync<BusinessRulesDto>("/api/public/rules", Json);
            Assert.Equal(rules, publicRules);
        }

        [Theory]
        [InlineData("capacity-above-db-limit", "maxSessionCapacity")]
        [InlineData("capacity-zero", "maxSessionCapacity")]
        [InlineData("max-shorter-than-min", "maxSessionMinutes")]
        [InlineData("deadline-too-long", "cancellationDeadlineHours")]
        [InlineData("freeze-max-below-min", "maxFreezeDays")]
        [InlineData("total-below-one-freeze", "maxTotalFreezeDays")]
        public async Task PutRules_Invalid_Returns400(string invalidCase, string field)
        {
            var rules = invalidCase switch
            {
                "capacity-above-db-limit" => SeedRules with { MaxSessionCapacity = 26 },
                "capacity-zero" => SeedRules with { MaxSessionCapacity = 0 },
                "max-shorter-than-min" => SeedRules with { MinSessionMinutes = 90, MaxSessionMinutes = 60 },
                "deadline-too-long" => SeedRules with { CancellationDeadlineHours = 73 },
                "freeze-max-below-min" => SeedRules with { MinFreezeDays = 10, MaxFreezeDays = 5 },
                "total-below-one-freeze" => SeedRules with { MaxFreezeDays = 30, MaxTotalFreezeDays = 20 },
                _ => throw new ArgumentOutOfRangeException(nameof(invalidCase)),
            };

            var response = await _admin.PutAsJsonAsync(RulesUrl, rules, Json);

            await AssertFieldErrorAsync(response, field);
        }

        #endregion

        #region Security

        [Theory]
        [InlineData(Url)]
        [InlineData(HoursUrl)]
        [InlineData(RulesUrl)]
        public async Task Put_WithoutToken_Returns401(string url)
        {
            var response = await factory.CreateHttpsClient().PutAsJsonAsync(url, new { }, Json);

            await AssertProblemAsync(response, HttpStatusCode.Unauthorized, "Auth.Unauthenticated");
        }

        [Theory]
        [InlineData(AppRoles.Member, Url)]
        [InlineData(AppRoles.Trainer, Url)]
        [InlineData(AppRoles.Member, RulesUrl)]
        [InlineData(AppRoles.Trainer, HoursUrl)]
        public async Task Put_AsNonAdmin_Returns403(string role, string url)
        {
            var client = await factory.CreateClientForRoleAsync(role);

            object body = url switch
            {
                Url => Seed with { GymName = "Hacked" },
                RulesUrl => SeedRules with { CancellationDeadlineHours = 0 },
                _ => new UpdateOpeningHoursRequest(SeedWeek, []),
            };

            var response = await client.PutAsJsonAsync(url, body, Json);

            await AssertProblemAsync(response, HttpStatusCode.Forbidden, "Auth.Forbidden");
        }

        [Theory]
        [InlineData(AppRoles.Member)]
        [InlineData(AppRoles.Trainer)]
        public async Task Get_AsNonAdmin_Returns403(string role)
        {
            var client = await factory.CreateClientForRoleAsync(role);

            var response = await client.GetAsync(Url);

            await AssertProblemAsync(response, HttpStatusCode.Forbidden, "Auth.Forbidden");
        }

        #endregion
    }
}
