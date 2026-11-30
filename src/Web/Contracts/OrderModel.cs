using System.ComponentModel.DataAnnotations;

namespace Web.Contracts;

public sealed class OrderLineModel
{
    [Required(ErrorMessage = "Код товару є обов'язковим.")]
    [StringLength(50, ErrorMessage = "Код товару не може перевищувати 50 символів.")]
    public string ProductId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Назва товару є обов'язковою.")]
    [StringLength(200, ErrorMessage = "Назва товару не може перевищувати 200 символів.")]
    public string Name { get; set; } = string.Empty;

    [Range(0.01, 10000000.0, ErrorMessage = "Ціна товару повинна бути більшою за нуль.")]
    public decimal Price { get; set; }

    [Range(1, 100000, ErrorMessage = "Кількість повинна бути більшою за нуль.")]
    public int Quantity { get; set; } = 1;

    public decimal Subtotal => Price * Quantity;
}

public sealed class OrderModel
{
    public string? Id { get; set; }

    [Required(ErrorMessage = "Ідентифікатор/ім'я клієнта є обов'язковим.")]
    [StringLength(100, ErrorMessage = "Ім'я клієнта не може перевищувати 100 символів.")]
    public string Customer { get; set; } = string.Empty;

    public DateTime? CreatedAt { get; set; } = DateTime.UtcNow;

    public string? Status { get; set; } = "Draft";

    public List<OrderLineModel> Lines { get; set; } = [];

    public decimal Total => Lines.Sum(l => l.Subtotal);
}
