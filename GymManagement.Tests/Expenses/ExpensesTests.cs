using GymManagement.Tests.Infrastructure;
using GymManagement.Tests.Memberships;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Expenses;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.Entities.Identity;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;
using static GymManagement.Tests.Infrastructure.HttpTestHelpers;

namespace GymManagement.Tests.Expenses
{
    /// <summary>
    /// Expenses: staff enter them and see only their own (and may fix one only on the day they entered it);
    /// the gym owner sees, changes and totals all of them. Filtered sums use dates in 2022, where no other test
    /// puts expenses.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public sealed class ExpensesTests(ApiFactory factory) : MembershipTestBase(factory)
    {
        private static readonly TimeZoneInfo Cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");

        private static DateOnly CairoToday => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Cairo));

        #region Staff and owner

        [Fact]
        public async Task Staff_AddsAnExpense_SeesOnlyTheirOwn_OwnerSeesAll()
        {
            var otherStaff = await NewStaffClientAsync();

            var mine = await CreateAsync(Admin, ExpenseCategory.Maintenance, 350m, CairoToday, "Treadmill belt");
            var theirs = await CreateAsync(otherStaff, ExpenseCategory.Internet, 500m, CairoToday, "Internet");

            Assert.Equal(ExpenseCategory.Maintenance, mine.Category);
            Assert.Equal(350m, mine.Amount);
            Assert.Equal("Treadmill belt", mine.Description);
            Assert.Equal("Test Admin", mine.CreatedBy);
            Assert.True(mine.CanEdit);

            var myList = await ListAsync(Admin, "pageSize=100");
            Assert.Contains(myList.Items, e => e.Id == mine.Id);
            Assert.DoesNotContain(myList.Items, e => e.Id == theirs.Id);

            var ownerList = await ListAsync(Owner, "pageSize=100");
            Assert.Contains(ownerList.Items, e => e.Id == mine.Id);
            Assert.Contains(ownerList.Items, e => e.Id == theirs.Id);
            Assert.All(ownerList.Items, e => Assert.True(e.CanEdit));

            // Someone else's expense doesn't exist for staff.
            await AssertProblemAsync(await Admin.GetAsync($"/api/expenses/{theirs.Id}"), HttpStatusCode.NotFound, "Expense.NotFound");
            await AssertProblemAsync(await Admin.PutAsJsonAsync($"/api/expenses/{theirs.Id}", Body(ExpenseCategory.Internet, 1m, CairoToday), Json),
                HttpStatusCode.NotFound, "Expense.NotFound");
            await AssertProblemAsync(await Admin.DeleteAsync($"/api/expenses/{theirs.Id}"), HttpStatusCode.NotFound, "Expense.NotFound");
        }

        [Fact]
        public async Task Staff_CanFixTheirExpenseOnTheSameDay_ButNotLater()
        {
            var today = await CreateAsync(Admin, ExpenseCategory.Water, 120m, CairoToday, "Water");
            var fixedOne = await (await Admin.PutAsJsonAsync($"/api/expenses/{today.Id}",
                Body(ExpenseCategory.Water, 210m, CairoToday, "Water, March"), Json)).ReadAsAsync<ExpenseResponse>();
            Assert.Equal(210m, fixedOne.Amount);
            Assert.Equal("Water, March", fixedOne.Description);

            var old = await CreateAsync(Admin, ExpenseCategory.Electricity, 900m, CairoToday.AddDays(-3));
            await Factory.WithDbAsync(async db =>
                await db.Expenses.Where(e => e.Id == old.Id).ExecuteUpdateAsync(s => s.SetProperty(e => e.CreatedAt, DateTime.UtcNow.AddDays(-2))));

            var listed = (await ListAsync(Admin, "pageSize=100")).Items.Single(e => e.Id == old.Id);
            Assert.False(listed.CanEdit);
            await AssertProblemAsync(await Admin.PutAsJsonAsync($"/api/expenses/{old.Id}", Body(ExpenseCategory.Electricity, 1m, CairoToday), Json),
                HttpStatusCode.Forbidden, "Expense.EditNotAllowed");
            await AssertProblemAsync(await Admin.DeleteAsync($"/api/expenses/{old.Id}"), HttpStatusCode.Forbidden, "Expense.EditNotAllowed");

            // The owner can still change it.
            var byOwner = await (await Owner.PutAsJsonAsync($"/api/expenses/{old.Id}",
                Body(ExpenseCategory.Electricity, 950m, CairoToday.AddDays(-3), "Electricity"), Json)).ReadAsAsync<ExpenseResponse>();
            Assert.Equal(950m, byOwner.Amount);
        }

        [Fact]
        public async Task Owner_DeletesAnExpense_ItLeavesTheListsAndTheTotals_AndIsAudited()
        {
            var day = new DateOnly(2022, 5, 10);
            var keep = await CreateAsync(Owner, ExpenseCategory.Cleaning, 100m, day, "Cleaning");
            var drop = await CreateAsync(Owner, ExpenseCategory.Cleaning, 40m, day, "Typo");

            Assert.Equal(HttpStatusCode.NoContent, (await Owner.DeleteAsync($"/api/expenses/{drop.Id}")).StatusCode);

            var list = await ListAsync(Owner, "from=2022-05-10&to=2022-05-10");
            Assert.Equal([keep.Id], list.Items.Select(e => e.Id));
            var summary = await SummaryAsync("from=2022-05-10&to=2022-05-10");
            Assert.Equal(100m, summary.Total);
            await AssertProblemAsync(await Owner.GetAsync($"/api/expenses/{drop.Id}"), HttpStatusCode.NotFound, "Expense.NotFound");

            await Factory.WithDbAsync(async db =>
            {
                // Soft delete: the row stays for the record, and the audit log says who removed it.
                Assert.True(await db.Expenses.IgnoreQueryFilters().AnyAsync(e => e.Id == drop.Id && e.IsDeleted));
                var id = drop.Id.ToString();
                Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "Expense.Created" && a.EntityId == id));
                Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "Expense.Deleted" && a.EntityId == id));
            });
        }

        #endregion

        #region Totals and filters

        [Fact]
        public async Task Summary_TotalsPerCategory_FollowTheFilters()
        {
            await CreateAsync(Owner, ExpenseCategory.Electricity, 700m, new DateOnly(2022, 2, 1));
            await CreateAsync(Owner, ExpenseCategory.Electricity, 300m, new DateOnly(2022, 2, 20));
            await CreateAsync(Admin, ExpenseCategory.Maintenance, 250.75m, new DateOnly(2022, 2, 21), "AC repair");
            await CreateAsync(Owner, ExpenseCategory.Rent, 5000m, new DateOnly(2022, 3, 1)); // outside the range

            var summary = await SummaryAsync("from=2022-02-01&to=2022-02-28");
            Assert.Equal(3, summary.Count);
            Assert.Equal(1250.75m, summary.Total);
            Assert.Equal(
                [new ExpenseCategoryTotal(ExpenseCategory.Electricity, 1000m, 2), new ExpenseCategoryTotal(ExpenseCategory.Maintenance, 250.75m, 1)],
                summary.ByCategory);

            var maintenance = await SummaryAsync("from=2022-02-01&to=2022-02-28&category=Maintenance");
            Assert.Equal(250.75m, maintenance.Total);

            var search = await ListAsync(Owner, "from=2022-02-01&to=2022-02-28&search=repair");
            Assert.Equal("AC repair", Assert.Single(search.Items).Description);

            // Newest day first.
            var list = await ListAsync(Owner, "from=2022-02-01&to=2022-02-28");
            Assert.Equal([new DateOnly(2022, 2, 21), new DateOnly(2022, 2, 20), new DateOnly(2022, 2, 1)], list.Items.Select(e => e.SpentOn));
        }

        [Fact]
        public async Task Export_HasEveryExpense_ForTheOwner()
        {
            await CreateAsync(Owner, ExpenseCategory.Equipment, 1800m, new DateOnly(2022, 7, 4), "Kettlebells");

            var response = await Owner.GetAsync("/api/expenses/summary?from=2022-07-04&to=2022-07-04");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var file = await Owner.GetAsync("/api/exports/expenses?from=2022-07-04&to=2022-07-04&format=csv");
            Assert.Equal(HttpStatusCode.OK, file.StatusCode);
            var csv = await file.Content.ReadAsStringAsync();
            Assert.StartsWith("Id,Day,Category,Amount", csv.TrimStart('\uFEFF'));
            Assert.Contains("Kettlebells", csv);
        }

        #endregion

        #region Rules and access

        [Theory]
        [InlineData(0, 0, "")]            // nothing spent
        [InlineData(-5, 0, "")]           // negative
        [InlineData(10.555, 0, "")]       // more than 2 decimals
        [InlineData(10, 1, "")]           // tomorrow
        [InlineData(10, 0, "long")]       // description over 300 characters
        public async Task InvalidExpense_Returns400(double amount, int daysFromToday, string description)
        {
            var body = new SaveExpenseRequest
            {
                Category = ExpenseCategory.Other,
                Amount = (decimal)amount,
                SpentOn = CairoToday.AddDays(daysFromToday),
                Description = description == "long" ? new string('x', 301) : null,
            };

            await AssertProblemAsync(await Admin.PostAsJsonAsync("/api/expenses", body, Json), HttpStatusCode.BadRequest, "Validation.Failed");
        }

        [Theory]
        [InlineData(AppRoles.Admin)]
        [InlineData(AppRoles.Trainer)]
        [InlineData(AppRoles.Member)]
        public async Task TotalsAndExport_AreTheOwnersOnly(string role)
        {
            var client = await Factory.CreateClientForRoleAsync(role);

            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/expenses/summary")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/exports/expenses")).StatusCode);
        }

        [Theory]
        [InlineData(AppRoles.Trainer)]
        [InlineData(AppRoles.Member)]
        public async Task TrainersAndMembers_CantTouchExpenses(string role)
        {
            var client = await Factory.CreateClientForRoleAsync(role);

            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/expenses")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await client.PostAsJsonAsync("/api/expenses", Body(ExpenseCategory.Other, 10m, CairoToday), Json)).StatusCode);
        }

        #endregion

        #region Helpers

        private static SaveExpenseRequest Body(ExpenseCategory category, decimal amount, DateOnly day, string? description = null)
            => new() { Category = category, Amount = amount, SpentOn = day, Description = description };

        private static async Task<ExpenseResponse> CreateAsync(HttpClient client, ExpenseCategory category, decimal amount, DateOnly day,
            string? description = null)
        {
            var response = await client.PostAsJsonAsync("/api/expenses", Body(category, amount, day, description), Json);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return await response.ReadAsAsync<ExpenseResponse>();
        }

        private static async Task<PagedResult<ExpenseResponse>> ListAsync(HttpClient client, string query)
            => (await client.GetFromJsonAsync<PagedResult<ExpenseResponse>>($"/api/expenses?{query}", Json))!;

        private async Task<ExpenseSummaryResponse> SummaryAsync(string query)
            => (await Owner.GetFromJsonAsync<ExpenseSummaryResponse>($"/api/expenses/summary?{query}", Json))!;

        /// <summary>A second reception account (each staff account sees only its own expenses).</summary>
        private async Task<HttpClient> NewStaffClientAsync()
            => ApiFactory.WithToken(Factory.CreateHttpsClient(), (await Factory.LoginAsync(await Factory.CreateUserAsync(AppRoles.Admin))).AccessToken);

        #endregion
    }
}
