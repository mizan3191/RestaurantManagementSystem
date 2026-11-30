namespace Restaurant.Web.Models;

public class POSLine
{
    public int ProductId { get; set; }
    public int SetMenuId { get; set; }
    public int Quantity { get; set; } = 1;
    public int SelectedSizeId { get; set; }
    public string? KitchenNote { get; set; }
}
