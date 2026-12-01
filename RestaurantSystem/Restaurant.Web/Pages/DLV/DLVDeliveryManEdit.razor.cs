using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;
using Restaurant.Common;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.DLV;
using Restaurant.Domain.DLV;

namespace Restaurant.Web.Pages.DLV;

public partial class DLVDeliveryManEdit(
    IDLVDelivery delivery,
    UserManager<ApplicationUser> userManager,
    IDbLogger logger,
    NavigationManager navigation) : SecurityPage
{
    private readonly IDLVDelivery m_Delivery = delivery;
    private readonly UserManager<ApplicationUser> m_Users = userManager;
    private readonly IDbLogger m_Log = logger;
    private readonly NavigationManager m_Navigation = navigation;

    [SupplyParameterFromQuery(Name = "id")]
    public int Id { get; set; }

    public DLV_DeliveryMan Model { get; set; } = new();
    public IList<ApplicationUser> Users { get; set; } = new List<ApplicationUser>();
    public bool IsEdit => Id > 0;
    public bool IsSaving { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            Users = await Task.Run(() => m_Users.Users.OrderBy(u => u.Email).ToList());

            if (IsEdit)
            {
                var existing = await Task.Run(() => m_Delivery.GetDeliveryMan(Id));
                if (existing is not null) Model = existing;
                else ErrorMessage = "Delivery man not found.";
            }
            else
            {
                Model = new DLV_DeliveryMan
                {
                    VehicleType = "Bike",
                    IsAvailable = true,
                    IsActive = true,
                    RecordedBy = await CurrentUserNameAsync(),
                    RecordedOn = DateTime.Now
                };
            }
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load the delivery man. Please try again.";
        }
    }

    private async Task SaveAsync()
    {
        try
        {
            IsSaving = true;
            ErrorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(Model.UserId))
            {
                ErrorMessage = "Select a registered user.";
                return;
            }

            if (!IsEdit)
            {
                var existingMen = await Task.Run(() => m_Delivery.GetAllDeliveryMen());
                if (existingMen.Any(r => string.Equals(r.UserId, Model.UserId, StringComparison.OrdinalIgnoreCase)))
                {
                    ErrorMessage = "This user is already a delivery man.";
                    return;
                }
            }

            Model.RecordedBy = await CurrentUserNameAsync();

            if (IsEdit) await Task.Run(() => m_Delivery.UpdateDeliveryMan(Model));
            else await Task.Run(() => m_Delivery.CreateDeliveryMan(Model));

            await EnsureDeliveryManRoleAsync();

            m_Navigation.NavigateTo(Navigator.DeliveryManList);
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not save the delivery man. Please try again.";
        }
        finally { IsSaving = false; }
    }

    private async Task EnsureDeliveryManRoleAsync()
    {
        var user = await m_Users.FindByIdAsync(Model.UserId);
        if (user is null || await m_Users.IsInRoleAsync(user, AppConstants.DeliveryMan)) return;

        var result = await m_Users.AddToRoleAsync(user, AppConstants.DeliveryMan);
        if (!result.Succeeded)
        {
            m_Log.Warning($"DeliveryMan role was not assigned to {user.Email}: " +
                string.Join("; ", result.Errors.Select(e => e.Description)));
        }
    }
}
