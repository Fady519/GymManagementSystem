namespace GymManagementDAL.Entities.Enums
{
    /// <summary>What the gym spent money on. Stored as text ("Electricity"), so adding kinds never renumbers old rows.</summary>
    public enum ExpenseCategory
    {
        /// <summary>Repairs of machines, the building, air conditioning...</summary>
        Maintenance = 0,

        Electricity = 1,
        Water = 2,
        Internet = 3,
        Rent = 4,

        /// <summary>Staff and trainer salaries.</summary>
        Salaries = 5,

        /// <summary>New machines, weights, mats...</summary>
        Equipment = 6,

        /// <summary>Cleaning services and supplies.</summary>
        Cleaning = 7,

        /// <summary>Anything else (the description says what).</summary>
        Other = 8
    }
}
