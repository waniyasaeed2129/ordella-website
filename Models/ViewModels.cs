using System.ComponentModel.DataAnnotations;

namespace Ordella_deliverable2.Models;

public class RegisterViewModel
{
    [Required, StringLength(80), Display(Name = "Full name")] public string FullName { get; set; } = "";
    [Required, EmailAddress, StringLength(120)] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 8)] public string Password { get; set; } = "";
    [Required, DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "The passwords do not match."), Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = "";
}

public class LoginViewModel
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    [Display(Name = "Keep me signed in")] public bool RememberMe { get; set; }
}

public class CheckoutViewModel
{
    [Required, StringLength(100), Display(Name = "Full name")] public string CustomerName { get; set; } = "";
    [Required, EmailAddress, StringLength(120), Display(Name = "Email")] public string CustomerEmail { get; set; } = "";
    [Required, StringLength(30), RegularExpression(@"^[0-9+()\-\s]{7,30}$", ErrorMessage = "Enter a valid phone number."), Display(Name = "Phone")]
    public string CustomerPhone { get; set; } = "";
    [Required, StringLength(300, MinimumLength = 5), Display(Name = "Delivery address")] public string DeliveryAddress { get; set; } = "";
    [StringLength(500), Display(Name = "Order notes (optional)")] public string? Notes { get; set; }
}

/// <summary>Seller onboarding: business category + first shop details.</summary>
public class OnboardingViewModel
{
    [Required(ErrorMessage = "Choose the type of business you are creating.")] public BusinessCategory? Category { get; set; }
    [Required, StringLength(80), Display(Name = "Shop name")] public string Name { get; set; } = "";
    [StringLength(120)] public string? Tagline { get; set; }
    [StringLength(500)] public string? Description { get; set; }
    [EmailAddress, StringLength(120), Display(Name = "Contact email (optional)")] public string? ContactEmail { get; set; }
    public IFormFile? BannerFile { get; set; }
    public IFormFile? LogoFile { get; set; }
    public List<string> SelectedSections { get; set; } = new();
}

public class ShopSettingsViewModel
{
    [Required, StringLength(80), Display(Name = "Shop name")] public string Name { get; set; } = "";
    [Required, StringLength(80), RegularExpression("^[a-z0-9]+(?:-[a-z0-9]+)*$", ErrorMessage = "Use lowercase letters, numbers and single hyphens."), Display(Name = "Store link")]
    public string Slug { get; set; } = "";
    [StringLength(120)] public string? Tagline { get; set; }
    [StringLength(500)] public string? Description { get; set; }
    [EmailAddress, StringLength(120), Display(Name = "Contact email (optional)")] public string? ContactEmail { get; set; }
    [Display(Name = "Business category")] public BusinessCategory BusinessCategory { get; set; }
    [Display(Name = "Storefront template")] public StorefrontTheme Theme { get; set; }
    [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Use a colour like #8a6d4b."), Display(Name = "Accent colour (Classic template)")]
    public string? AccentColor { get; set; }
    public IFormFile? BannerFile { get; set; }
    public IFormFile? LogoFile { get; set; }
    public bool RemoveBanner { get; set; }
    public bool RemoveLogo { get; set; }
    public string? CurrentBannerUrl { get; set; }
    public string? CurrentLogoUrl { get; set; }
    /// <summary>Font colours for each of the shop's sections (edited on the Shop Settings page).</summary>
    public List<SectionColorInput> SectionColors { get; set; } = new();
}

public class SectionColorInput
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Use a colour like #8a6d4b."), Display(Name = "Heading colour")]
    public string? TitleColor { get; set; }
    [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Use a colour like #8a6d4b."), Display(Name = "Text colour")]
    public string? TextColor { get; set; }
}

public class ProductFormViewModel
{
    public int? Id { get; set; }
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [StringLength(600)] public string? Description { get; set; }
    [Range(0.01, 10000000, ErrorMessage = "Enter a price greater than 0.")] public decimal Price { get; set; }
    [Display(Name = "Section")] public int? SectionId { get; set; }
    [Display(Name = "Available to order")] public bool IsAvailable { get; set; } = true;
    public IFormFile? ImageFile { get; set; }
    public bool RemoveImage { get; set; }
    public string? CurrentImageUrl { get; set; }
}

public class SectionFormViewModel
{
    [Required, StringLength(60, MinimumLength = 1), Display(Name = "Section name")] public string Name { get; set; } = "";
}

public class SectionListItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsVisible { get; set; }
    public int SortOrder { get; set; }
    public int ProductCount { get; set; }
}

public class SectionsPageViewModel
{
    public List<SectionListItem> Sections { get; set; } = new();
    public List<string> MissingSuggestions { get; set; } = new();
    public BusinessCategory Category { get; set; }
    public int UnsectionedProducts { get; set; }
}

public class CalendarDay
{
    public DateOnly Date { get; set; }
    public bool InMonth { get; set; }
    public int OrderCount { get; set; }
    public bool IsToday { get; set; }
    public bool IsSelected { get; set; }
}

public class CalendarViewModel
{
    public int Year { get; set; }
    public int Month { get; set; }
    public string MonthName => new DateTime(Year, Month, 1).ToString("MMMM yyyy");
    public List<CalendarDay> Days { get; set; } = new();
    public DateOnly? SelectedDate { get; set; }
    public List<CustomerOrder> SelectedOrders { get; set; } = new();
    public int MonthOrderCount { get; set; }
    public decimal MonthRevenue { get; set; }
    public DateOnly Previous => new DateOnly(Year, Month, 1).AddMonths(-1);
    public DateOnly Next => new DateOnly(Year, Month, 1).AddMonths(1);
    public string TimeZoneName { get; set; } = "UTC";
}

public class NotificationItem
{
    public int OrderId { get; set; }
    public string OrderNumber { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Status { get; set; } = "";
    public string CurrentStatus { get; set; } = "";
    public decimal Total { get; set; }
    public DateTime ChangedAt { get; set; }
    public bool IsNewOrder => Status == OrderStatus.Received;
}

public class OrderListViewModel
{
    public List<CustomerOrder> Orders { get; set; } = new();
    public string? StatusFilter { get; set; }
    public Dictionary<string, int> Counts { get; set; } = new();
}

/// <summary>Guest order page (confirmation + tracking).</summary>
public class GuestOrderViewModel
{
    public required CustomerOrder Order { get; init; }
    public required string Token { get; init; }
    public required string TrackingUrl { get; init; }
    public bool JustPlaced { get; init; }
}
