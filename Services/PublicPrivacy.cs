using System.Text.Json.Serialization.Metadata;
using DropshipOpsVN.Data;

namespace DropshipOpsVN.Services;

/// <summary>Web mở cho mọi người xem, nên tên khách hàng chỉ hiện đủ khi người xem đã đăng nhập.</summary>
public static class PublicPrivacy
{
    private static readonly HttpContextAccessor Accessor = new();

    public static string Name(string? fullName) =>
        Accessor.HttpContext?.User.Identity?.IsAuthenticated == true
            ? fullName ?? string.Empty
            : DropshipOpsSeeder.MaskCustomerName(fullName);

    /// <summary>Áp cho mọi thuộc tính CustomerName trong JSON trả ra, để API mới không lộ tên khách.</summary>
    public static void MaskJson(JsonTypeInfo type)
    {
        foreach (var p in type.Properties)
        {
            if (p.PropertyType != typeof(string) || p.Get == null || !string.Equals(p.Name, "customerName", StringComparison.OrdinalIgnoreCase)) continue;
            var read = p.Get;
            p.Get = o => Name((string?)read(o));
        }
    }
}
