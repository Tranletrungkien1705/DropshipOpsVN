using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;
using DropshipOpsVN.Data;

namespace DropshipOpsVN.Services;

/// <summary>Web mở cho mọi người xem, nên dữ liệu cá nhân chỉ hiện đủ khi người xem đã đăng nhập.</summary>
public static partial class PublicPrivacy
{
    private static readonly HttpContextAccessor Accessor = new();

    private static bool IsSignedIn => Accessor.HttpContext?.User.Identity?.IsAuthenticated == true;

    // Tên người thao tác do hệ thống tự ghi, không phải tên người thật.
    private static readonly HashSet<string> SystemActors = new(StringComparer.OrdinalIgnoreCase)
    {
        "Hệ thống", "Automation Engine", "Chủ Shop", "Vận hành Shop", "Người dùng"
    };

    [GeneratedRegex(@"[\w.+-]+@[\w-]+(\.[\w-]+)+")]
    private static partial Regex EmailRx();

    [GeneratedRegex(@"(?<!\w)(\+?84|0)[ .-]?\d(?:[ .-]?\d){7,9}(?!\w)")]
    private static partial Regex PhoneRx();

    [GeneratedRegex(@"(?<=Phân quyền ).+?(?= -> )")]
    private static partial Regex GrantedNameRx();

    public static string Name(string? fullName) =>
        IsSignedIn ? fullName ?? string.Empty : DropshipOpsSeeder.MaskCustomerName(fullName);

    /// <summary>Che giá trị theo tên trường; trường không chứa dữ liệu cá nhân được trả nguyên.</summary>
    public static string? Field(string fieldName, string? value)
    {
        if (IsSignedIn || string.IsNullOrEmpty(value)) return value;
        return fieldName.ToLowerInvariant() switch
        {
            "customername" or "fullname" or "ownerfullname" or "kocname" or "creatorname" => Name(value),
            "actorname" or "actor" or "reconciledby" => SystemActors.Contains(value) ? value : value.Contains('@') ? Text(value) : Name(value),
            "phone" or "customerphone" or "ownerphone" => value.Contains('*') ? value : OrderCodService.MaskPhone(value),
            "contactchannel" => value.Contains(':') ? value[..(value.IndexOf(':') + 1)] + " ***" : Text(value),
            "recipienttarget" or "detailsummary" or "notes" or "email" or "owneremail" or "createdby" or "inspectedby" => Text(value),
            _ => value
        };
    }

    private static string Text(string value) =>
        GrantedNameRx().Replace(PhoneRx().Replace(EmailRx().Replace(value, "***"), m => OrderCodService.MaskPhone(m.Value)), m => Name(m.Value));

    /// <summary>Áp cho mọi thuộc tính chuỗi trong JSON trả ra, để API mới không lộ dữ liệu cá nhân.</summary>
    public static void MaskJson(JsonTypeInfo type)
    {
        foreach (var p in type.Properties)
        {
            if (p.PropertyType != typeof(string) || p.Get == null) continue;
            var (read, name) = (p.Get, p.Name);
            p.Get = o => Field(name, (string?)read(o));
        }
    }

    /// <summary>JSON đã lưu sẵn (ảnh chụp báo cáo do người đăng nhập tạo) cũng phải che khi khách mở liên kết.</summary>
    public static JsonNode? MaskStored(string json)
    {
        var root = JsonNode.Parse(json);
        if (!IsSignedIn) Walk(root);
        return root;
    }

    private static void Walk(JsonNode? node)
    {
        if (node is JsonArray list) foreach (var item in list) Walk(item);
        if (node is not JsonObject obj) return;
        foreach (var (key, child) in obj.ToList())
        {
            if (child is JsonValue v && v.GetValueKind() == JsonValueKind.String) obj[key] = Field(key, v.GetValue<string>());
            else Walk(child);
        }
    }
}
