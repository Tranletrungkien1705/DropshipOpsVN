using DropshipOpsVN.Models;

namespace DropshipOpsVN.Services;

/// <summary>
/// Động cơ Phân tích Thị trường &amp; Đối thủ Đa chiều 360° (2025–2026) cho 15 ngành hàng TMĐT Việt Nam:
/// đối chiếu đối thủ thực tế, 4 kịch bản Unit Economics, lỗi 1–2★, Bull/Bear, Pháp lý/C/O Form E/QCVN và liên kết tìm kiếm trực tiếp.
/// </summary>
public sealed class SourcingIntelligenceService
{
    private sealed record CategoryIntel(
        List<string> Strengths,
        List<string> Weaknesses,
        string BestChannels,
        string RecommendedPlaybook);

    private sealed record CategoryComplianceProfile(
        string HsCodeHint,
        string ImportDutyMfnVsFormE,
        string SpecializedInspection,
        string TypicalCodReturnBand,
        string PackagingAndWarrantyNote);

    private sealed record KeywordRule(
        string[] Keywords,
        string InferredCategory,
        List<CompetitorBenchmarkDto> Competitors,
        List<BuyerPainPointDto> PainPoints);

    private static readonly Dictionary<string, CategoryIntel> CategoryKnowledge = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Vật dụng văn phòng"] = new(
            new() { "Nhu cầu tái mua định kỳ quanh năm (Q1 khai xuân, Q3 tựu trường, cuối năm B2B).", "Ít lỗi kỹ thuật, gần như không phát sinh bảo hành hay đổi trả theo size.", "Dễ đóng combo bộ 12–24 cây hoặc set sổ + bút quà tặng văn phòng." },
            new() { "Đồ đại trà (bút lẻ <35k, khay nhựa thường) bị tổng kho Đồng Xuân/Kim Biên phá giá và lỗ phí hạ tầng 3.000đ/đơn.", "AOV đơn lẻ dưới 50.000đ bị phí sàn + đóng gói ăn 30–40%+ doanh thu.", "Cần bán theo hộp/combo hoặc in logo B2B mới giữ được biên ròng >=15%." },
            "Shopee Search + Combo TikTok Shop + Zalo B2B văn phòng",
            "Tránh bán lẻ từng cây/món dưới 60k; ghép Hộp 12–24 bút hoặc Combo 149k–299k, hoặc chào lô B2B tối thiểu 50 bộ."
        ),
        ["Công nghệ & Desk Setup"] = new(
            new() { "AOV cao (200k–900k), hệ số giá x2.4–x3.3 và biên ròng vượt trội khi lấy xưởng Thâm Quyến.", "Tệp khách dân văn phòng/dev sẵn sàng chi tiền nâng cấp góc làm việc, tỷ lệ hoàn COD thấp (8–15%).", "Hình ảnh/video trước-sau setup bàn làm việc cực dễ viral trên TikTok & Reels." },
            new() { "Phải kiểm định CR (QCVN 4/9/BKHCN, QCVN 101/BTTTT cho pin/sạc) và dán tem phụ NĐ 43 tránh khóa gian hàng.", "Khách dễ đánh 1★ nếu sạc GaN chia cổng không đúng kỳ vọng hoặc chân sạc lỏng.", "Vòng đời mẫu mã phụ kiện nhanh, cần xoay vòng tồn kho mỗi 45–60 ngày." },
            "TikTok Shop Video/Live (phí 10%+6%) + Shopee Mall/Search + Landing Page",
            "Kèm sơ đồ chia công suất Wattage Matrix trên ảnh #2, ghép cáp 100W E-Marker tăng AOV và bảo hành điện tử 1 đổi 1."
        ),
        ["Gia dụng thông minh"] = new(
            new() { "Giải quyết nỗi đau tức thì (xay tỏi, giữ nhiệt, lau nhà, bảo quản bếp) -> chốt đơn ngẫu hứng nhanh.", "Video demo công năng 15 giây có tỷ lệ chuyển đổi (CVR) cao vượt trội.", "Phù hợp chạy cả TikTok Affiliate lẫn Shopee Search." },
            new() { "Hàng cồng kềnh dễ bị tính cân quy đổi (D×R×C / 6000) làm đội giá vốn.", "Đồ tiếp xúc thực phẩm (bình 304, hộp) cần QCVN 12-1/12-3/BYT; đồ cắm điện cần CR QCVN 4/9.", "Tổng kho Kim Biên / Đồng Xuân cạnh tranh sát giá trên mẫu phổ thông." },
            "TikTok Shop Video Demo + Shopee Search + Facebook Reels Ads",
            "Ưu tiên SKU gọn nhẹ <0.5kg; bán theo set 3–6 hộp hoặc tặng ron silicon/cọ rửa + hướng dẫn tiếng Việt chống lỗi vận hành."
        ),
        ["Chăm sóc cá nhân"] = new(
            new() { "Trọng lượng siêu nhẹ (0.08–0.3kg), chi phí vận chuyển quốc tế thấp nhất sàn.", "Nhu cầu lặp lại hàng tháng -> xây tệp khách quen mua lại rất tốt.", "Dễ kẹp KOC review trải nghiệm thực tế và bán combo 2–3 món." },
            new() { "Phí sàn Shopee nhóm Làm đẹp cao nhất thị trường (15.5–17% cố định + 6% thanh toán + 3.000đ).", "Mỹ phẩm/dung dịch bắt buộc Phiếu công bố mỹ phẩm (NĐ 93/2016/NĐ-CP) mới được lên sàn chuẩn.", "Thiết bị pin/nước (tăm nước, máy rửa mặt) hay bị lỗi hở ron sạc 2–3%." },
            "TikTok Shop KOC Affiliate + Shopee Search + Zalo CSKH tái mua",
            "Tập trung thiết bị chăm sóc cơ học/điện tử nhẹ kèm tem QR bảo hành 1 đổi 1; bán combo tặng đầu tăm/bông tẩy trang nâng AOV."
        ),
        ["Phụ kiện Ô tô & Du lịch"] = new(
            new() { "Ngành có phí cố định Shopee thấp nhất (~3.5% Ô tô / 1.5% Xe máy) và TikTok (~8.5%), tạo dư địa lãi ròng rộng nhất.", "Chủ xe ít nhạy cảm giá, tỷ lệ bom hàng COD thấp (~6–10%).", "Dễ up-sell combo tiện ích nội thất xe (bơm lốp + cầu chì, cam + thẻ Endurance)." },
            new() { "Dashcam có Wi-Fi/4G bắt buộc chứng nhận hợp quy ICT (QCVN 54/BTTTT).", "Nhiệt độ cabin mùa hè VN >60°C làm chảy keo 3M rẻ và phồng pin Li-ion.", "Bạt phủ xe nặng cần kiểm soát kích thước từng dòng xe (Sedan/SUV/MPV)." },
            "Shopee Search (phí 3.5%+6%) + TikTok Shop Video + Facebook Ads tệp chủ xe",
            "Dùng cam siêu tụ điện + keo 3M VHB + phim tĩnh điện; bắt buộc ghép thẻ nhớ High-Endurance hoặc tặng cầu chì 15A kèm bơm lốp."
        ),
        ["Thú cưng & Học tập"] = new(
            new() { "Chủ nuôi thú cưng (repeat rate >35%) và phụ huynh chi tiêu mạnh tay theo cảm xúc.", "Video thú cưng dùng máy ăn/lược hơi nước thu hút view organic miễn phí cao.", "Dễ bán kèm phụ kiện tiêu hao (lõi lọc nước, túi rác, hạt hút ẩm)." },
            new() { "Thức ăn nguồn gốc động vật cần kiểm dịch Bộ NN&PTNT; cát mèo nặng 2.5–10kg tốn cước nếu không đi cont.", "Máy cho ăn Wi-Fi OEM hay kẹt hạt hoặc mất kết nối App -> hoàn đơn.", "Nhà cây/trụ cào cồng kềnh dễ bị tính cước theo m³ (2.7M–3.7M/m³)." },
            "TikTok Shop Organic/Affiliate + Shopee Search (phí 10%+6%)",
            "Chốt combo máy lọc nước + set lõi lọc, ghi rõ kích thước hạt (mm) cho máy ăn, cam kết đủ ký & hút chân không cho cát mèo."
        ),
        ["Mẹ & Bé"] = new(
            new() { "Khách hàng trung thành cực cao, giỏ hàng dễ ghép 3–5 món mỗi đơn (tỷ lệ hoàn COD thấp 5–10%).", "Shopee giữ phí cố định nhóm thiết yếu Mẹ & Bé ở mức 10–10.5%.", "Nhu cầu sinh mới ổn định quanh năm." },
            new() { "Đồ chơi trẻ <16 tuổi (Montessori gỗ) bắt buộc hợp quy QCVN 3:2019/BKHCN & dấu CR.", "Bình sữa PPSU/máy hâm sữa bị nhạy cảm cực mạnh về hàng giả và mùi nhựa.", "Lỗi cặn canxi mâm nhiệt hoặc bẹp van khí dễ gây đánh giá 1★." },
            "Shopee Search (10%+6%) + TikTok Livestream Mẹ Bỉm + Nhóm Cộng đồng",
            "Kèm HDSD tiếng Việt trực quan (cách vệ sinh van khí, tẩy cặn axit citric), tem phụ NĐ 43 + tem QR chính hãng."
        ),
        ["Sức khỏe & Thể thao"] = new(
            new() { "Xu hướng Pickleball, chạy bộ, tập tại nhà giữ sức mua tăng trưởng đều.", "Dụng cụ cơ học (dây kháng lực, gối, đai) gần như không hỏng vặt.", "Dễ kết hợp KOC thể thao chạy hoa hồng 15–20%." },
            new() { "Tránh nhập/bán vợt nhái nhãn Joola/Selkirk (rủi ro khóa shop bản quyền & QLTT).", "Máy đo huyết áp thuộc TTBYT Loại B (NĐ 98/2021) cần công bố tiêu chuẩn áp dụng.", "Thảm TPE/gối cao su non nặng/cồng kềnh cần hút chân không hoặc đi cont." },
            "TikTok Shop Affiliate KOC Thể thao + Shopee Search",
            "Làm OEM thương hiệu riêng hoặc combo Newbie Ready (vợt + bóng + quấn cán + túi); đo thực tế độ dày thước kẹp & tỷ trọng foam."
        ),
        ["Thời trang & Phụ kiện (Không size)"] = new(
            new() { "Không size (kính râm, dây đồng hồ, ví, tất, mũ) loại bỏ rủi ro tồn kho chết S/M/L/XL.", "Trọng lượng siêu nhẹ, biên gộp rộng (x2.5–x4.0).", "Dễ ghép combo nhiều màu / hộp quà tặng khắc tên." },
            new() { "Tỷ lệ hoàn ngành Thời trang cao nhất sàn (15–35%, chạm 40% ngày Mega Sale).", "Mũ bảo hiểm bắt buộc hợp quy QCVN 2:2021/BKHCN & tem CR.", "Dễ bị 1★ do nhầm ngàm Apple Watch (38/40/41 vs 42/44/45/49mm) hoặc tròng kính không phân cực." },
            "TikTok Shop Lookbook/Live + Shopee (bắt buộc bật PiShip 2k chống hoàn)",
            "Tặng thẻ test phân cực, bảng quy đổi ngàm mm rõ trên ảnh bìa, quay video đóng gói có mã vận đơn chống tráo hoàn."
        ),
        ["Smart Home & Decor"] = new(
            new() { "Giá trị cảm nhận cao (perceived value), dễ bán 250k–600k với giá xưởng 20–45 tệ.", "Cực kỳ ăn ảnh trong video decor ban đêm (tỷ lệ lưu & share cao).", "Ít bị so giá trần trụi như hàng tiêu dùng nhanh." },
            new() { "Ghế/pegboard nặng hoặc cồng kềnh dễ móp méo/thiếu ốc vít nếu gói sơ sài.", "Không dùng trademark IKEA (Skadis) cho hàng OEM để tránh khóa shop.", "Đèn LED/đồng hồ OEM hay lỗi mất pin nhớ giờ hoặc nguồn adapter nóng." },
            "TikTok Shop Video Decor + Shopee Search + Landing Page Ads",
            "Tạo combo 'Desk Setup Không Khoan Tường' (Pegboard + ngàm kẹp + đèn); bọc xốp 4 góc + tặng kèm tua-vít/ốc dự phòng + pin CR2032."
        ),
        ["Cắm trại & Outdoor"] = new(
            new() { "Tệp khách glamping/trekking thu nhập tốt, hay mua trọn bộ nhiều món trong 1 đơn.", "Phụ kiện gấp gọn (đèn đội đầu IPX7, ghế mini, bếp gọn) tối ưu chi phí kho.", "Hình ảnh thiên nhiên tạo nội dung quảng cáo khác biệt hẳn đối thủ." },
            new() { "Nhu cầu mang tính mùa vụ (mùa khô, lễ 30/4, cuối tuần).", "Lều lớn 2–4 người nặng cần đi line chậm/cont, tránh thấm nước do lều 1 lớp.", "Đèn pin OEM dễ bị khách chê pin ảo nếu không công bố dung lượng thật." },
            "TikTok Shop Video Trải nghiệm + Shopee + Cộng đồng Camping",
            "Bán Combo Dã ngoại trọn gói (Lều tự bung + đèn cảm biến vẫy tay + tấm tarp) kèm clip xịt nước test chống thấm PU2000mm+."
        ),
        ["Dụng cụ DIY & Sửa chữa"] = new(
            new() { "Tệp khách nam mua hàng dứt khoát, tỷ lệ hoàn COD thấp nhất (<8%).", "Shopee giữ phí cố định nhóm Công cụ/Nhà cửa ở mức ~10%, ít lỗi thời theo trend.", "Biên gộp phụ kiện tiêu hao (mũi khoan, đầu vít, đá cắt, pin phụ) đạt 40–60%." },
            new() { "Thân máy chính (Hukan, Dekton, Total) cạnh tranh giá công khai gay gắt.", "Dụng cụ kim loại nặng dễ đội cước lẻ nếu không tính kỹ trọng lượng thực.", "Pin lithium máy khoan cần bảo hành mạch & cell pin rõ ràng." },
            "Shopee Search (10%+6%) + TikTok Shop Demo Cận cảnh + Facebook Ads",
            "Bán thân máy hệ sinh thái chân pin phổ thông M21 kèm gói mũi khoan/đầu vít biên cao; quay video test lực siết không cắt ghép."
        ),
        ["Thiết bị Livestream & Creator"] = new(
            new() { "Làn sóng KOC/Affiliate VN giúp nhu cầu mic không dây, đèn, máy in đơn nhiệt tăng mạnh.", "AOV cao (350k–1.65M), phí sàn TikTok nhóm Tech chỉ ~10%+6%.", "Chính các seller/creator là tệp khách sẵn sàng chốt đơn nhanh." },
            new() { "Phân loại đầu cắm Lightning / Type-C / 3.5mm dễ giao nhầm nếu không tách SKU rõ.", "Máy in đơn nhiệt (Xprinter/HPRT) cần hỗ trợ cài driver & bảo hành đầu in.", "Cạnh tranh mạnh từ Goojodoq, Boya, Ulanzi chính hãng." },
            "TikTok Shop + Shopee Mall/Search + Cộng đồng Seller/Creator",
            "Ghi rõ bảng tương thích iPhone/Android/Win/Mac trên ảnh #1; tặng kèm bông lọc gió/cáp chuyển/cuộn giấy nhiệt A6."
        ),
        ["Quà tặng Doanh nghiệp B2B"] = new(
            new() { "Đơn hàng số lượng lớn (50–500 set/đơn), cọc 50% trước -> 0% bom COD, 0% phí sàn.", "Phí khắc laser/in logo tại xưởng TQ chỉ 1–3 tệ/sp hoặc gia công tại HN/HCM trong 3–5 ngày.", "Biên lợi nhuận tuyệt đối trên mỗi hợp đồng rất lớn." },
            new() { "Doanh nghiệp bắt buộc yêu cầu Hóa đơn điện tử GTGT hợp lệ -> phải nhập chính ngạch có tờ khai.", "Rủi ro in sai màu Pantone hoặc trễ deadline hội nghị.", "Sạc dự phòng quà tặng bắt buộc đạt hợp quy CR (QCVN 101/BTTTT) và mới 100%." },
            "Zalo B2B + Landing Page Doanh nghiệp + Email/LinkedIn Procurement",
            "Trữ sẵn phôi bình 304/sổ/bút tại kho HN/HCM, duyệt Mockup 2D + mẫu thật 24h, đóng hộp âm dương lót EVA + xuất HĐĐT VAT 8%/10%."
        ),
        ["Đồ chơi Giáo dục & STEM"] = new(
            new() { "Phụ huynh ưu tiên đồ chơi tránh màn hình (Montessori, STEM, kính hiển vi) -> AOV 180k–450k.", "Cạnh tranh ít khốc liệt hơn đồ chơi nhựa siêu nhân đại trà.", "Dễ quay video cha mẹ chơi cùng con để chạy Ads & Affiliate." },
            new() { "Bắt buộc Chứng nhận hợp quy & dấu CR theo QCVN 3:2019/BKHCN (trẻ <16 tuổi).", "Thiếu 1 mảnh ghép hoặc hướng dẫn toàn tiếng Trung sẽ ăn đánh giá 1★ ngay.", "Phải cảnh báo độ tuổi (3+/6+) và chi tiết nhỏ trên nhãn phụ NĐ 43." },
            "TikTok Shop Video Giáo dục + Facebook Ads Phụ huynh + Shopee",
            "Kẹp tờ HDSD tiếng Việt A5 + QR video lắp ráp chi tiết; cân kiểm tra đủ linh kiện từng hộp trước khi niêm phong."
        )
    };

    private static readonly Dictionary<string, CategoryComplianceProfile> ComplianceProfiles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Vật dụng văn phòng"] = new("HS 9608 (Bút) / 4820 (Sổ) / 7616 (Giá đỡ nhôm)", "MFN 15–25% ➔ C/O Form E giảm về 0% thuế NK (+ VAT 8% theo NQ 204/2025 đến 31/12/2026)", "Không thuộc diện kiểm tra chuyên ngành đặc thù; bắt buộc Tem nhãn phụ tiếng Việt NĐ 43/2017 & tránh hàng nhái Thiên Long/Deli/M&G.", "5% – 10% (rất thấp)", "Bọc chống gãy ngòi/móp góc bìa; bán theo hộp 12–24 cây để triệt tiêu tác động phí hạ tầng 3.000đ."),
        ["Công nghệ & Desk Setup"] = new("HS 8504.40 (Sạc GaN) / 8507.60 (Pin) / 8544 (Cáp)", "MFN 0–15% ➔ C/O Form E 0% thuế NK (+ VAT 8%/10% tùy phụ lục loại trừ NĐ 174/2025)", "BẮT BUỘC chứng nhận hợp quy CR: QCVN 101/BTTTT (Pin/Quạt pin), QCVN 4 & QCVN 9/BKHCN (Sạc/Đèn 220V) + NĐ 43.", "8% – 15%", "Test 100% cổng Type-C & công suất trước xuất kho; dán tem QR bảo hành điện tử 1 đổi 1 30 ngày."),
        ["Gia dụng thông minh"] = new("HS 7323 (Inox 304) / 8509 (Máy xay/ép) / 3924 (Hộp nhựa)", "MFN 15–25% ➔ C/O Form E 0% thuế NK (+ VAT 8% NQ 204/2025)", "Tiếp xúc thực phẩm: QCVN 12-1 & 12-3:2011/BYT + Tự công bố (NĐ 15/2018). Đồ cắm điện: CR QCVN 4 & 9/BKHCN.", "10% – 18%", "Hàng dễ vỡ/cồng kềnh cần thùng carton 2 lớp + túi khí góc; kèm thẻ hướng dẫn an toàn & ron silicon dự phòng."),
        ["Chăm sóc cá nhân"] = new("HS 8509.80 (Tăm nước/Rửa mặt) / 8516.32 (Lược điện) / 9615", "MFN 15–20% ➔ C/O Form E 0% thuế NK (+ VAT 8%/10%)", "Thiết bị điện cá nhân kiểm tra an toàn điện/pin; nếu kèm dung dịch/mỹ phẩm bắt buộc Phiếu công bố mỹ phẩm (NĐ 93/2016) + NĐ 43.", "10% – 20%", "Lỗi pin/hở ron sạc chiếm 2–3%; tặng nút silicon che cổng sạc + QR hướng dẫn sạc chuẩn 5V/1A–2A."),
        ["Phụ kiện Ô tô & Du lịch"] = new("HS 8414.80 (Bơm lốp) / 8525.89 (Dashcam) / 8708 (Phụ kiện xe)", "MFN 5–20% ➔ C/O Form E 0% thuế NK (+ VAT 8%/10%)", "Dashcam có Wi-Fi/BT/4G bắt buộc Hợp quy ICT (QCVN 54:2020/BTTTT); bơm pin lithium tuân thủ nhãn phụ NĐ 43 & an toàn pin.", "6% – 10%", "Dùng siêu tụ điện + 3M VHB chịu nhiệt >70°C; bơm lốp tặng kèm cầu chì 15A + đầu kẹp đồng xả nhanh."),
        ["Thú cưng & Học tập"] = new("HS 3824 / 1404 (Cát mèo) / 8509 / 3924 (Máy ăn/uống)", "MFN 5–15% ➔ C/O Form E 0% thuế NK (+ VAT 8%)", "Thức ăn nguồn gốc động vật BẮT BUỘC kiểm dịch Bộ NN&PTNT; cát mèo & thiết bị điện cần nhãn phụ NĐ 43 (NSX/HSD, điện áp).", "8% – 14%", "Cát mèo hút chân không + bao chống ẩm 2 lớp; máy ăn ghi rõ kích thước hạt tương thích (mm) chống kẹt."),
        ["Mẹ & Bé"] = new("HS 3924.10 (Bình sữa) / 8516.79 (Máy hâm sữa) / 8715 (Xe đẩy)", "MFN 10–20% ➔ C/O Form E 0% thuế NK (+ VAT 8%)", "Đồ chơi trẻ <16 tuổi BẮT BUỘC hợp quy CR theo QCVN 3:2019/BKHCN; bình/máy cần chứng minh BPA-free & nhãn phụ NĐ 43 đầy đủ.", "5% – 10%", "Kèm HDSD tiếng Việt (cách thông van Air-Free, tẩy cặn axit citric) + tem phụ NĐ 43 & tem QR chống giả."),
        ["Sức khỏe & Thể thao"] = new("HS 9506 (Dụng cụ thể thao) / 9019 (Súng massage) / 9018 (Máy đo HA)", "MFN 0–15% ➔ C/O Form E 0% thuế NK (+ VAT 8%/10%)", "Máy đo huyết áp là TTBYT Loại B (NĐ 98/2021 & TT 05/2022) phải Công bố tiêu chuẩn áp dụng; tránh nhái thương hiệu Joola/Selkirk.", "8% – 15%", "Bóng/dây quấn cán đóng set Combo Newbie Ready; thảm TPE/gối cao su hút chân không giảm cân nặng quy đổi."),
        ["Thời trang & Phụ kiện (Không size)"] = new("HS 9004 (Kính) / 9113 (Dây đồng hồ) / 4202 (Ví) / 6506 (Mũ BH)", "MFN 12–25% ➔ C/O Form E 0% thuế NK (+ VAT 8%)", "Mũ bảo hiểm xe máy BẮT BUỘC hợp quy & tem CR theo QCVN 2:2021/BKHCN; phụ kiện khác tuân thủ nhãn phụ chất liệu NĐ 43.", "15% – 35% (tới 40% Mega Sale)", "Bắt buộc bật PiShip (2.000đ) trên Shopee để miễn 100% ship hoàn; quay video đóng gói có mã vận đơn."),
        ["Smart Home & Decor"] = new("HS 9405 (Đèn LED) / 9401 (Ghế) / 7326 (Pegboard thép)", "MFN 10–25% ➔ C/O Form E 0% thuế NK (+ VAT 8%)", "Đèn cắm nguồn 220V kiểm tra an toàn điện/EMC; tránh dùng trademark IKEA Skadis trên hàng OEM; lưu ý NĐ 43 & C/O Form E.", "8% – 14%", "Bọc xốp định hình 4 góc chống móp Pegboard; tặng kèm bộ ốc dự phòng tách túi + pin CR2032 cho đồng hồ LED."),
        ["Cắm trại & Outdoor"] = new("HS 6306.22 (Lều) / 8513.10 (Đèn pin) / 9401.79 (Ghế xếp)", "MFN 12–20% ➔ C/O Form E 0% thuế NK (+ VAT 8%)", "Hàng lều/bạt cồng kềnh cần khai đúng trọng lượng/khối (m³) và mã HS trên C/O Form E (tick ô 13 nếu qua công ty TM).", "8% – 14%", "Kèm túi rút chống nước + dây chằng gió; test chống thấm vòi xịt trước giao lô."),
        ["Dụng cụ DIY & Sửa chữa"] = new("HS 8467.21 (Khoan pin) / 8205 (Tua vít/Đồ nghề)", "MFN 0–15% ➔ C/O Form E 0% thuế NK (+ VAT 8%)", "Dụng cụ cầm tay cơ khí thông quan thuận lợi; máy dùng pin/cắm điện 220V rà soát quy chuẩn an toàn điện & pin.", "5% – 8% (thấp nhất sàn)", "Đóng hộp nhựa cứng có khay định hình mũi khoan/đầu vít; bán kèm phụ kiện tiêu hao để kéo biên gộp 40–60%."),
        ["Thiết bị Livestream & Creator"] = new("HS 8518 (Micro) / 8443.32 (Máy in nhiệt) / 9405 (Đèn ring)", "MFN 0–10% ➔ C/O Form E 0% thuế NK (+ VAT 8%/10%)", "Micro không dây 2.4GHz kiểm tra quy chuẩn vô tuyến/EMC (QCVN 54/BTTTT nếu thuộc danh mục); máy in nhiệt cần NĐ 43 & bảo hành đầu in.", "8% – 12%", "Dán tem phân loại Lightning/Type-C nổi bật bên ngoài hộp; chèn link QR video cài driver cho máy in Xprinter/HPRT."),
        ["Quà tặng Doanh nghiệp B2B"] = new("HS 9617 (Bình giữ nhiệt) / 4820 (Sổ) / 8507 (Sạc dự phòng)", "MFN 15–25% ➔ C/O Form E 0% thuế NK (tick ô 13 Third-Party Invoicing nếu qua trading) + VAT 8% NQ 204/2025", "Bắt buộc tờ khai chính ngạch để xuất HĐĐT GTGT khấu trừ cho DN; sạc dự phòng BẮT BUỘC mới 100% + CR QCVN 101/BTTTT; bình giữ nhiệt đạt QCVN 12-3/BYT.", "0% – 2% (cọc 50% theo HĐ)", "Duyệt Mockup 2D + mẫu thật trước sản xuất; đóng hộp âm dương lót EVA dày + bọc màng co từng hộp."),
        ["Đồ chơi Giáo dục & STEM"] = new("HS 9503.00 (Đồ chơi giáo dục / mô hình lắp ráp)", "MFN 10–20% ➔ C/O Form E 0% thuế NK (+ VAT 8%)", "BẮT BUỘC Chứng nhận hợp quy & gắn dấu CR theo QCVN 3:2019/BKHCN (TT 09/2019/TT-BKHCN) + cảnh báo độ tuổi NĐ 43.", "6% – 11%", "Cân kiểm đủ chi tiết trước khi đóng hộp; kẹp tờ HDSD lắp ráp tiếng Việt A5 + mã QR video hướng dẫn.")
    };

    private static readonly Dictionary<string, (List<CompetitorBenchmarkDto> Competitors, List<BuyerPainPointDto> PainPoints)> CategoryCompetitorDefaults =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Vật dụng văn phòng"] = (
                new()
                {
                    new() { CompetitorName = "Thiên Long Official Store", Channel = "Shopee Mall / Tiki Trading / Lazada", PriceRangeLabel = "3.500đ–5.000đ/cây · Hộp 20: 60k–85k", TypicalPackSize = "Hộp 10–20 cây / Combo 3–5 món", MonthlyDemandSignal = "Hàng chục nghìn đơn/tháng, giữ giá phân phối chặt", EdgeOverUs = "Thương hiệu quốc dân, Mall uy tín & phân phối phủ toàn quốc", WeaknessToExploit = "Biên sỉ Thiên Long rất mỏng (~10–15%), mẫu mã bảo thủ, ít set desk setup" },
                    new() { CompetitorName = "Deli Official Store", Channel = "Shopee Mall / TikTok Shop Mall", PriceRangeLabel = "5.000đ–10.000đ/cây · Hộp 12: 45k–65k · Sổ 45k–120k", TypicalPackSize = "Hộp 12 cây / Combo sổ + bút", MonthlyDemandSignal = "Dẫn đầu Flash Sale VPP & Tựu trường", EdgeOverUs = "Giá Flash Sale trợ giá sâu ngày đôi, đa dạng SKU", WeaknessToExploit = "Hàng tồn kho lâu hay khô ngòi; ít gói quà tặng văn phòng cao cấp" },
                    new() { CompetitorName = "Tổng kho Đồng Xuân / Ba Nhất", Channel = "Shopee Shop Thường / B2B Sỉ", PriceRangeLabel = "2.500đ–4.000đ/cây · Kệ/Giá đỡ 45k–150k", TypicalPackSize = "Lốc 20–50 cái hoặc đơn sỉ", MonthlyDemandSignal = "Xả hàng giá sàn cực thấp", EdgeOverUs = "Nhập cont trực tiếp nên giá vốn thấp hơn 15–20% so với nhập lẻ", WeaknessToExploit = "Đóng gói sơ sài, dễ mẻ góc kệ/thiếu ốc, không có CSKH & QR hướng dẫn" }
                },
                new()
                {
                    new() { Complaint = "Bút tắc mực, cào giấy do hàng tồn kho cũ hoặc không có sáp bịt đầu ngòi", FrequencyLabel = "Rất phổ biến (38% đánh giá 1–2★)", WinningCounterMove = "Cam kết 'Lô sản xuất mới 2026' có sáp bịt đầu ngòi, bán hộp 12–24 cây + tặng 3 ngòi dự phòng" },
                    new() { Complaint = "Giá đỡ nhôm mỏng ọp ẹp, rung lắc khi gõ; kệ gỗ MDF mẻ góc, thiếu ốc", FrequencyLabel = "Phổ biến (29% đánh giá 1–2★)", WinningCounterMove = "Spec nhôm dày >=3–4mm, chốt trục kép + bọc xốp 4 góc và túi ốc dự phòng dán ngoài" },
                    new() { Complaint = "Sổ tay giấy mỏng <70gsm thấm mực sang mặt sau, gáy keo dễ bung", FrequencyLabel = "Thường gặp (22% đánh giá 1–2★)", WinningCounterMove = "Dùng giấy Ivory 100–120gsm + quay video test bút gel không thấm mực" }
                }
            ),
            ["Công nghệ & Desk Setup"] = (
                new()
                {
                    new() { CompetitorName = "Baseus Official Store", Channel = "Shopee Mall / TikTok Shop / LazMall", PriceRangeLabel = "GaN 65W: 300k–550k · Cáp 100W: 60k–150k", TypicalPackSize = "1 củ hoặc Combo Củ + Cáp", MonthlyDemandSignal = "Top 1 phụ kiện sạc bán chạy tại VN", EdgeOverUs = "Nhận diện thương hiệu mạnh, bao bì đẹp, bảo hành Mall 12T", WeaknessToExploit = "Giá bán cao hơn OEM Thâm Quyến 35–45%, ít tùy biến combo desk setup" },
                    new() { CompetitorName = "Ugreen Official Store", Channel = "Shopee Mall / Lazada / Tiki", PriceRangeLabel = "Nexode 65W: 330k–610k (bản Robot 500k–700k)", TypicalPackSize = "Đơn lẻ hoặc Combo cáp 100W", MonthlyDemandSignal = "Tệp khách kỹ tính & dân dev ổn định", EdgeOverUs = "Độ hoàn thiện cao, chứng nhận an toàn rõ ràng", WeaknessToExploit = "Mức giá trung-cao (>400k), ít làm video hook ngắn trên TikTok" },
                    new() { CompetitorName = "Jisulife & Goojodoq Official", Channel = "TikTok Shop / Shopee Mall", PriceRangeLabel = "Goojodoq 110k–330k · Jisulife 350k–650k", TypicalPackSize = "1 quạt + dây đeo", MonthlyDemandSignal = "Bùng nổ hàng chục nghìn đơn/tháng mùa nóng", EdgeOverUs = "Hệ thống KOC phủ dày đặc, giá sale sâu ngày đôi", WeaknessToExploit = "Quạt giá rẻ hay chai pin ảo, cánh cạ lồng kêu rè khi rơi nhẹ" }
                },
                new()
                {
                    new() { Complaint = "Củ sạc GaN / pin dự phòng cắm nhiều cổng bị sụt công suất chậm, nóng ngắt", FrequencyLabel = "Rất phổ biến (41% đánh giá 1–2★)", WinningCounterMove = "Chèn Sơ đồ chia công suất (Wattage Matrix) ngay ảnh #2 & ghép Combo Củ + Cáp 100W E-Marker" },
                    new() { Complaint = "Quạt/pin bị tụt % ảo (50%→0%), chai pin do sạc nhầm củ sạc nhanh PD >18W", FrequencyLabel = "Phổ biến (31% đánh giá 1–2★)", WinningCounterMove = "In cảnh báo 'Không sạc qua đêm bằng củ PD công suất lớn' + tặng dây đeo & túi đựng" },
                    new() { Complaint = "Đèn bàn/LED nhấp nháy tần số cao gây mỏi mắt, lỏng chân Type-C", FrequencyLabel = "Thường gặp (19% đánh giá 1–2★)", WinningCounterMove = "Đăng video quay slow-motion smartphone chứng minh không nhấp nháy & CRI Ra>=90" }
                }
            ),
            ["Gia dụng thông minh"] = (
                new()
                {
                    new() { CompetitorName = "LocknLock Official Store", Channel = "Shopee Mall / TikTok / Lazada / Tiki", PriceRangeLabel = "Xay tỏi 90k–130k · Bình 304: 150k–350k · Hộp: 50k–400k", TypicalPackSize = "1 bình hoặc Set 3–6 hộp", MonthlyDemandSignal = "Dẫn đầu ngành gia dụng chính hãng VN", EdgeOverUs = "Uy tín thương hiệu Hàn Quốc, hệ thống phân phối & Mall cực lớn", WeaknessToExploit = "Giá bán lẻ cao gấp 2–3x hàng OEM cùng chất liệu SUS304" },
                    new() { CompetitorName = "Elmich Official Store", Channel = "Shopee Mall / Lazada / Siêu thị", PriceRangeLabel = "Bình giữ nhiệt 120k–350k · Gia dụng 50k–350k", TypicalPackSize = "Đơn lẻ hoặc Combo bếp", MonthlyDemandSignal = "Bán ổn định nhờ tệp gia đình tin dùng", EdgeOverUs = "Chính sách bảo hành rõ ràng, chuẩn châu Âu", WeaknessToExploit = "Thiết kế ít bắt trend TikTok giới trẻ, giá cao hơn OEM" },
                    new() { CompetitorName = "Inochi Official Store", Channel = "Shopee Mall / TikTok Shop / Bách Hóa", PriceRangeLabel = "Hộp 30k–150k · Bình 80k–200k", TypicalPackSize = "Combo 3–6 hộp / Bộ lau", MonthlyDemandSignal = "Tăng trưởng mạnh nhờ thiết kế tối giản Nhật Bản", EdgeOverUs = "Sản xuất trong nước không tốn cước biên giới, giá mềm", WeaknessToExploit = "Ít dòng thiết bị điện thông minh / không dây tiện ích" }
                },
                new()
                {
                    new() { Complaint = "Máy xay mini cháy IC sạc, trục nhựa bị tòe mô-tơ quay nhưng lưỡi dao đứng im", FrequencyLabel = "Rất phổ biến (39% đánh giá 1–2★)", WinningCounterMove = "Chọn xưởng dùng trục truyền động thép không gỉ + thẻ bảo hành đổi mới 30 ngày" },
                    new() { Complaint = "Bình giữ nhiệt mất nhiệt sau 1–2h, rỉ nước nắp, bong sơn đáy bình", FrequencyLabel = "Phổ biến (33% đánh giá 1–2★)", WinningCounterMove = "Chụp cận cảnh dấu dập SUS304/316 lòng bình + tặng kèm ron silicon dự phòng & đế chống móp (<5k COGS)" },
                    new() { Complaint = "Hộp thủy tinh/kệ inox bị móp vỡ góc trong quá trình giao liên tỉnh", FrequencyLabel = "Thường gặp (24% đánh giá 1–2★)", WinningCounterMove = "Đóng carton 2 lớp + túi khí góc, bán theo set 3–6 món để gánh phí đóng gói" }
                }
            ),
            ["Chăm sóc cá nhân"] = (
                new()
                {
                    new() { CompetitorName = "Halio Official (Lixibox / Hasaki)", Channel = "Shopee Mall / Hasaki / Lixibox", PriceRangeLabel = "Halio Mini 350k–450k · Sonic 315k–650k", TypicalPackSize = "Máy + Combo bông tẩy trang / sữa rửa mặt", MonthlyDemandSignal = "Top đầu thiết bị làm đẹp tầm trung tại VN", EdgeOverUs = "Bảo hành 1 đổi 1 chính hãng, phủ Hasaki/Lixibox", WeaknessToExploit = "Giá cao gấp 2–3x OEM, khách săn sale phải chờ ngày đôi" },
                    new() { CompetitorName = "H2ofloss Official Store", Channel = "Shopee Mall / TikTok Shop / h2ofloss.vn", PriceRangeLabel = "HF-6/9P: 380k–550k · HF-P11 2026: 500k–650k", TypicalPackSize = "1 máy + 5–6 đầu tăm", MonthlyDemandSignal = "Thương hiệu tăm nước bán chạy nhất phân khúc <600k", EdgeOverUs = "Hệ sinh thái đầu tăm thay thế sẵn có, giá dễ tiếp cận hơn Waterpik (1.7–2.7M)", WeaknessToExploit = "Hay lỗi hở nút cao su che cổng sạc gây vào nước chập IC" },
                    new() { CompetitorName = "Silcot & Foreo / Koria", Channel = "Shopee Mall / TikTok Shop", PriceRangeLabel = "Silcot 45k–65k · Lược Koria 150k–350k · Foreo 1.2M–4.5M", TypicalPackSize = "Set 3–4 hộp bông hoặc máy + tinh dầu", MonthlyDemandSignal = "Nhu cầu tái mua bông/lược liên tục hàng tháng", EdgeOverUs = "Tệp khách trung thành cao", WeaknessToExploit = "Foreo quá đắt (>1.2M), lược rẻ dễ có mùi nhựa cháy" }
                },
                new()
                {
                    new() { Complaint = "Hở nắp cao su che cổng sạc gây vào nước chập mạch, tụt pin nhanh", FrequencyLabel = "Rất phổ biến (42% đánh giá 1–2★)", WinningCounterMove = "Tặng kèm 2 nút bịt silicon dự phòng + tem QR hướng dẫn xả sạc chuẩn & bảo hành 1 đổi 1" },
                    new() { Complaint = "Gương LED vỡ mặt kính khi ship; lược điện mùi khét nhựa hoặc lỏng dây xoay 360°", FrequencyLabel = "Phổ biến (28% đánh giá 1–2★)", WinningCounterMove = "Bọc xốp định hình 2 lớp nguyên khối cho gương LED; chọn lược không dây ion âm chuẩn nhiệt" },
                    new() { Complaint = "Lông silicon máy rửa mặt cứng gây rát da hoặc tia tăm nước yếu/nghẹt van", FrequencyLabel = "Thường gặp (21% đánh giá 1–2★)", WinningCounterMove = "Tặng đầu tăm 2 chiều hoặc chế độ rung dịu + video test tia nước thực tế" }
                }
            ),
            ["Phụ kiện Ô tô & Du lịch"] = (
                new()
                {
                    new() { CompetitorName = "70mai Official Store", Channel = "Shopee Mall / TikTok Shop / Đại lý", PriceRangeLabel = "Bơm TP03/TP07: 800k–1.35M · Cam M300–A810: 900k–6M", TypicalPackSize = "1 thiết bị (thường chưa kèm thẻ nhớ)", MonthlyDemandSignal = "Thống lĩnh phân khúc phụ kiện ô tô công nghệ", EdgeOverUs = "App ổn định, cộng đồng chủ xe lớn, giá tầm trung", WeaknessToExploit = "Ít tặng kèm thẻ nhớ High-Endurance hoặc cầu chì dự phòng; bản không dây giá >1.1M" },
                    new() { CompetitorName = "Vietmap Official Store", Channel = "Shopee Mall / Hệ thống Gara", PriceRangeLabel = "Cam C61–SpeedMap M1: 2.5M–6.5M", TypicalPackSize = "Cam + gói Vietmap Live", MonthlyDemandSignal = "Chuẩn mực cảnh báo tốc độ tại VN", EdgeOverUs = "Dữ liệu biển báo giao thông VN độc quyền", WeaknessToExploit = "Giá rất cao (>2.5M), bỏ trống phân khúc phụ kiện tiện ích 150k–700k" },
                    new() { CompetitorName = "Baseus / Xiaomi / Areon", Channel = "Shopee / Chợ Trời / Quận 5 HCM", PriceRangeLabel = "Bơm 600k–950k · Giá đỡ 120k–350k · Nước hoa 150k–500k", TypicalPackSize = "Đơn lẻ hoặc Combo nội thất xe", MonthlyDemandSignal = "Phí sàn Shopee chỉ ~3.5%+6% giúp seller giữ biên cực tốt", EdgeOverUs = "Phân phối rộng, mẫu mã bắt mắt", WeaknessToExploit = "Nước hoa dạng lỏng hay rỉ làm chảy nhựa táp-lô; đế hút cao su rơi dưới nắng" }
                },
                new()
                {
                    new() { Complaint = "Keo 3M / đế hút chảy rơi dưới nắng cabin mùa hè; nước hoa rỉ tinh dầu làm ố/chảy nhựa táp-lô", FrequencyLabel = "Rất phổ biến (44% đánh giá 1–2★)", WinningCounterMove = "Dùng cam siêu tụ điện + keo 3M VHB + phim tĩnh điện; bán sáp thơm khô / khuếch tán gốm thay chai lỏng" },
                    new() { Complaint = "Cam báo lỗi thẻ nhớ chậm hoặc bơm lốp làm đứt cầu chì tẩu / nóng bỏng tay đầu van", FrequencyLabel = "Phổ biến (34% đánh giá 1–2★)", WinningCounterMove = "Bắt buộc ghép Combo Cam + Thẻ High-Endurance U3; bơm lốp tặng cầu chì 15A + đầu kẹp đồng xả nhanh" },
                    new() { Complaint = "Bạt phủ xe mỏng mục lớp bạc sau 2–3 tháng, làm xước dăm sơn xe tối màu", FrequencyLabel = "Thường gặp (22% đánh giá 1–2★)", WinningCounterMove = "Spec vải Oxford 3 lớp + lót bông chần chống xước + bảng size chuẩn từng dòng xe Sedan/SUV/MPV" }
                }
            ),
            ["Thú cưng & Học tập"] = (
                new()
                {
                    new() { CompetitorName = "Petkit Official Store", Channel = "Shopee Mall / petkitvietnam.com", PriceRangeLabel = "Cát 5in1: 80k–140k/túi (thùng 4: 350k–500k) · Máy ăn: 1.95M–4.29M", TypicalPackSize = "Thùng 4 túi hoặc Combo máy + lõi lọc", MonthlyDemandSignal = "Thương hiệu Smart Pet dẫn đầu phân khúc trung-cao", EdgeOverUs = "App thông minh, hệ sinh thái đồng bộ", WeaknessToExploit = "Giá máy ăn 2–4 triệu vượt ngân sách đại đa số người nuôi mèo mới" },
                    new() { CompetitorName = "Paddy Pet Shop / Helipet", Channel = "Shopee / TikTok Shop / Chuỗi Pet", PriceRangeLabel = "Máy lọc nước 150k–600k · Phụ kiện 70k–500k", TypicalPackSize = "Máy + set lõi lọc thay thế", MonthlyDemandSignal = "Chuỗi bán lẻ pet có tệp khách lặp lại >35%", EdgeOverUs = "Tư vấn chăm sóc thú cưng tốt, giao nhanh nội thành", WeaknessToExploit = "Phụ thuộc nguồn nhập sỉ trung gian, giá cao hơn xưởng 1688 30–40%" },
                    new() { CompetitorName = "Petsin & Shop OEM Shopee", Channel = "Shopee / TikTok Shop", PriceRangeLabel = "Lược hơi nước 70k–150k · Trụ cào 120k–1.5M", TypicalPackSize = "1 món + tặng catnip/túi rác", MonthlyDemandSignal = "Video mèo thích thú dễ đạt triệu view organic", EdgeOverUs = "Giá rẻ dễ chốt đơn ngẫu hứng", WeaknessToExploit = "Cát dễ mốc/hụt ký, nhà cây gỗ mỏng thiếu ốc & mùi keo nồng" }
                },
                new()
                {
                    new() { Complaint = "Cát đậu nành vón kém, ẩm mốc xanh/đỏ do mất chân không hoặc hụt cân nặng bao 6L", FrequencyLabel = "Rất phổ biến (38% đánh giá 1–2★)", WinningCounterMove = "Cam kết đủ ký, hút chân không chuẩn, bao đổi trả ngay nếu bao bị xì hơi hoặc ẩm mốc" },
                    new() { Complaint = "Máy cho ăn OEM kẹt hạt to/dẹt, rớt Wi-Fi; lược hơi nước rỉ nước làm ướt sũng lông mèo", FrequencyLabel = "Phổ biến (30% đánh giá 1–2★)", WinningCounterMove = "Ghi rõ kích thước hạt tương thích (mm), tặng gói hút ẩm + lược răng bo tròn silicone êm" },
                    new() { Complaint = "Trụ cào/nhà cây nhỏ hơn ảnh, thiếu ốc lắp ráp và mùi keo công nghiệp hắc", FrequencyLabel = "Thường gặp (22% đánh giá 1–2★)", WinningCounterMove = "Chụp kích thước thực tế cạnh mèo thật + tặng tua-vít mini & ốc đánh số bước lắp" }
                }
            ),
            ["Mẹ & Bé"] = (
                new()
                {
                    new() { CompetitorName = "Fatzbaby Official (KidsPlaza / Con Cưng)", Channel = "Shopee Mall / KidsPlaza / Con Cưng", PriceRangeLabel = "Máy hâm đơn 350k–600k · Duo 550k–850k · Quick 750k–1.1M", TypicalPackSize = "1 máy hoặc Combo máy + bình", MonthlyDemandSignal = "Thương hiệu máy hâm sữa phổ biến nhất VN", EdgeOverUs = "Phân phối phủ khắp chuỗi Mẹ & Bé, bảo hành chính hãng", WeaknessToExploit = "Đế nhiệt dễ đóng cặn canxi; giá niêm yết ít khuyến mãi ngoài chuỗi" },
                    new() { CompetitorName = "Moaz BéBé Official", Channel = "Shopee Mall / TikTok Shop / Tiki", PriceRangeLabel = "Siêu tốc 460k–850k · Không dây 930k–1.15M · Đa năng 1.8M–2.5M", TypicalPackSize = "Combo đi sinh / máy đa năng", MonthlyDemandSignal = "Tăng trưởng mạnh phân khúc mẹ bỉm hiện đại", EdgeOverUs = "Thiết kế đẹp, bảo hành 12T đổi mới", WeaknessToExploit = "Giá tầm cao (930k–2.5M), kén tệp khách tỉnh" },
                    new() { CompetitorName = "Moyuum / Hegen / Baobaohao", Channel = "Shopee Mall / Shop Nhập khẩu", PriceRangeLabel = "Moyuum 320k–390k · Hegen 380k–580k · Baobaohao 1M–2.6M", TypicalPackSize = "Set 2 bình hoặc Combo xe đẩy + đệm", MonthlyDemandSignal = "Đơn giá cao, tỷ lệ hoàn thấp (5–10%)", EdgeOverUs = "Độ nhận diện thương hiệu mẹ bỉm cực lớn", WeaknessToExploit = "Rủi ro hàng trộn giả khiến mẹ bỉm e dè shop lạ nếu thiếu tem QR & nhãn phụ" }
                },
                new()
                {
                    new() { Complaint = "Núm bình Moyuum bị bẹp do bít van Air-Free; máy hâm sữa đóng cặn canxi liệt cảm ứng", FrequencyLabel = "Rất phổ biến (36% đánh giá 1–2★)", WinningCounterMove = "Kèm tờ hướng dẫn tiếng Việt trực quan: cách thông van khí & vệ sinh cặn bằng axit citric" },
                    new() { Complaint = "Lo ngại hàng giả/trộn (mờ vạch chia) hoặc balo/đồ chơi có mùi nhựa nồng khi tiệt trùng", FrequencyLabel = "Phổ biến (32% đánh giá 1–2★)", WinningCounterMove = "Dán tem phụ NĐ 43 ghi rõ nhựa PPSU BPA-free + tem QR xác thực chính hãng/lô nhập" },
                    new() { Complaint = "Xe đẩy giá rẻ kẹt khớp gấp mở 1 tay, bánh xoay 360° bị rít hoặc tải trọng yếu", FrequencyLabel = "Thường gặp (20% đánh giá 1–2★)", WinningCounterMove = "Quay video test tải thực tế 15–20kg & gấp mở 1 tay + kiểm QC bánh xe trước khi xuất" }
                }
            ),
            ["Sức khỏe & Thể thao"] = (
                new()
                {
                    new() { CompetitorName = "Joola / Selkirk / Facolos / Kamito", Channel = "PickZone / Hùng Hà / Tiến Dinh / Shopee", PriceRangeLabel = "OEM 250k–450k · SLK 1.9M–2.9M · Pro 1.8M–6M+", TypicalPackSize = "Combo vợt + bóng + quấn cán", MonthlyDemandSignal = "Pickleball bùng nổ mạnh 2025–2026 tại VN", EdgeOverUs = "Chính hãng chuẩn thi đấu USAPA", WeaknessToExploit = "Giá vợt hãng 2–6M quá cao cho người mới chơi (tìm phân khúc 350k–650k)" },
                    new() { CompetitorName = "Xiaomi / Booster / Yunmai / Omron", Channel = "Shopee Mall / Lazada / Thiết bị y tế", PriceRangeLabel = "Súng massage 600k–2.5M · Cân 250k–700k · Omron 450k–2.5M", TypicalPackSize = "1 máy + hộp đựng đầu massage", MonthlyDemandSignal = "Nhu cầu tập tại nhà & theo dõi sức khỏe tăng đều", EdgeOverUs = "Motor bền, công bố chuẩn TBYT (Omron)", WeaknessToExploit = "Súng OEM 100k–500k pin yếu/đứng motor; bỏ trống gói combo tập văn phòng" },
                    new() { CompetitorName = "Aolikes & Shop Thảm TPE OEM", Channel = "Shopee / TikTok Shop", PriceRangeLabel = "Kháng lực 15k–120k · Thảm TPE 35k–300k · Gối Ema 70k–700k", TypicalPackSize = "Set 3–5 dây hoặc Combo Thảm + Dây", MonthlyDemandSignal = "Sản lượng cao, ít hỏng vặt", EdgeOverUs = "Giá rất rẻ, nhẹ cước", WeaknessToExploit = "Thảm mỏng giao thiếu mm, gối xẹp lép & mùi nhựa nồng" }
                },
                new()
                {
                    new() { Complaint = "Thảm TPE/gối cao su non bị xẹp, mùi nhựa độc hại; vợt Pickleball OEM bung viền sau 2 buổi", FrequencyLabel = "Rất phổ biến (37% đánh giá 1–2★)", WinningCounterMove = "Đo độ dày bằng thước kẹp trên video, chọn carbon T700 ép nhiệt + combo Newbie Ready (vợt + bóng + túi)" },
                    new() { Complaint = "Súng massage OEM tì nhẹ là đứng motor, pin tụt 100%→0% sau 5 phút; cân lệch ký", FrequencyLabel = "Phổ biến (29% đánh giá 1–2★)", WinningCounterMove = "Dùng motor không chổi than (brushless) hiển thị lực tì + bảo hành 1 đổi 1 30 ngày" },
                    new() { Complaint = "Đai chống gù cấn nách, hầm bí; bản rung điện tử nhanh đứt mạch sạc", FrequencyLabel = "Thường gặp (22% đánh giá 1–2★)", WinningCounterMove = "Ưu tiên đai vải lưới thoáng khí có đệm vai rời, bỏ qua mẫu cảm biến rung giá rẻ hay lỗi vặt" }
                }
            ),
            ["Thời trang & Phụ kiện (Không size)"] = (
                new()
                {
                    new() { CompetitorName = "KDEAM / RockBros / Xiaomi TS", Channel = "Shopee / TikTok Shop", PriceRangeLabel = "Kính phổ thông 35k–90k · TR90 KDEAM/RockBros 120k–300k", TypicalPackSize = "Kính + hộp cứng + thẻ test phân cực", MonthlyDemandSignal = "Bán mạnh mùa nắng & du lịch", EdgeOverUs = "Gọng TR90 nhẹ, tròng polarized thật", WeaknessToExploit = "Shop rẻ bán tròng nhựa giả polarized gây chóng mặt" },
                    new() { CompetitorName = "Coolmate / Goya / Redikick / elago", Channel = "Shopee Mall / TikTok Shop", PriceRangeLabel = "Tất/Đồ nén 70k–250k · Dây Apple Watch 25k–250k (elago 300k+)", TypicalPackSize = "Combo 3–5 đôi tất hoặc 2–3 dây màu", MonthlyDemandSignal = "Phụ kiện không size xoay vòng vốn cực nhanh", EdgeOverUs = "Thương hiệu local brand uy tín", WeaknessToExploit = "Dây đồng hồ giá rẻ hay giao nhầm ngàm 38/40/41mm vs 42/44/45/49mm" },
                    new() { CompetitorName = "GenKleather / Bụi Leather / Mũ Royal", Channel = "Shopee / TikTok Shop / Ninh Hiệp", PriceRangeLabel = "Ví PU 30k–80k · Ví da bò 100k–300k · Mũ Royal 250k–700k", TypicalPackSize = "Ví + thắt lưng / Hộp quà khắc tên", MonthlyDemandSignal = "Quà tặng nam giới bán ổn định quanh năm", EdgeOverUs = "Hàng da thật & mũ đạt chuẩn CR QCVN 2:2021", WeaknessToExploit = "Tỷ lệ hoàn ngành Thời trang 15–35% nếu ảnh lệch màu hoặc thiếu bảng quy đổi" }
                },
                new()
                {
                    new() { Complaint = "Giao nhầm ngàm dây Apple Watch (40mm vs 45mm), tất combo thiếu đôi/tụt gót, ví quá nhỏ không vừa tiền Việt", FrequencyLabel = "Rất phổ biến (40% đánh giá 1–2★)", WinningCounterMove = "Gắn bảng quy đổi Series/mm & kích thước tờ tiền ngay ảnh #1 + kiểm đếm cân trọng lượng gói" },
                    new() { Complaint = "Kính râm không phân cực thật gây lóa; ví quảng cáo da bò nhưng thực chất là PU mùi nhựa", FrequencyLabel = "Phổ biến (31% đánh giá 1–2★)", WinningCounterMove = "Tặng kèm thẻ test phân cực + mẫu da nhỏ test lửa & dịch vụ khắc tên hộp quà" },
                    new() { Complaint = "Dây silicone bí mồ hôi gây mẩn đỏ; dây kim loại rỉ sét, sắc cạnh xước tay", FrequencyLabel = "Thường gặp (21% đánh giá 1–2★)", WinningCounterMove = "Chọn dây dù Alpine/Trail hoặc silicone fluoroelastomer mềm mịn + bật PiShip giảm rủi ro hoàn 40%" }
                }
            ),
            ["Smart Home & Decor"] = (
                new()
                {
                    new() { CompetitorName = "Baseus / Xiaomi Mijia (Light Bar)", Channel = "Shopee Mall / TikTok Shop", PriceRangeLabel = "Baseus i-Wok 350k–750k · Xiaomi Mijia 650k–950k", TypicalPackSize = "1 đèn thanh + remote không dây", MonthlyDemandSignal = "Biên gộp cao, tỷ lệ hoàn thấp (<10%)", EdgeOverUs = "CRI Ra95, núm xoay 2.4GHz ổn định", WeaknessToExploit = "Giá Xiaomi 650k–950k khá cao; OEM remote tương đương bán 389k–449k chốt nhanh hơn" },
                    new() { CompetitorName = "Sihoo / HyperWork / Epione", Channel = "ThinkPro / GearVN / Shopee Mall", PriceRangeLabel = "OEM 1.2M–2.5M · Sihoo M18/M57 2.2M–3.3M · HyperWork 3M–7M", TypicalPackSize = "1 ghế + phụ kiện lắp ráp", MonthlyDemandSignal = "Nhu cầu WFH & Gaming Desk Setup tăng liên tục", EdgeOverUs = "Bảo hành piston 3–5 năm tại hệ thống lớn", WeaknessToExploit = "Cước nặng & khách hay phàn nàn thiếu ốc/lắp khó ở phân khúc OEM" },
                    new() { CompetitorName = "Sidohome / Micofi / Xách tay Skadis", Channel = "Shopee / TikTok Shop", PriceRangeLabel = "LED RGB 70k–600k · Pegboard 80k–700k · Đồng hồ LED 60k–250k", TypicalPackSize = "Combo Pegboard + ngàm kẹp bàn + móc", MonthlyDemandSignal = "Video decor ban đêm có tỷ lệ share/save cao", EdgeOverUs = "Nhiều combo nhỏ dễ mua theo bộ", WeaknessToExploit = "Pegboard thép mỏng dễ móp góc khi ship; đồng hồ LED mất điện quên giờ" }
                },
                new()
                {
                    new() { Complaint = "Pegboard móp méo khi giao, thiếu ngàm kẹp bàn; khách không muốn khoan tường", FrequencyLabel = "Rất phổ biến (36% đánh giá 1–2★)", WinningCounterMove = "Bán Combo 'Desk Setup Không Khoan Tường' (Bảng + ngàm kẹp cạnh bàn + móc) bọc xốp 4 góc" },
                    new() { Complaint = "Đồng hồ LED mất điện là reset giờ (thiếu pin cúc áo), LED RGB nóng adapter & chết mắt", FrequencyLabel = "Phổ biến (29% đánh giá 1–2★)", WinningCounterMove = "Tặng sẵn pin CR2032 nhớ giờ + nguồn 5V ổn định; test đốt sáng 48h lô mẫu" },
                    new() { Complaint = "Đèn màn hình ngàm lỏng xước viền hoặc hắt sáng ngược gây lóa màn hình", FrequencyLabel = "Thường gặp (22% đánh giá 1–2★)", WinningCounterMove = "Lót đệm silicon dày ở ngàm kẹp + quay clip test góc chiếu quang học bất đối xứng" }
                }
            ),
            ["Cắm trại & Outdoor"] = (
                new()
                {
                    new() { CompetitorName = "Naturehike Official / Đại lý VN", Channel = "Shopee Mall / Lazada / Shop Outdoor", PriceRangeLabel = "Lều 2–4N PU2000mm+: 1.1M–3.5M · Đệm/Tarp 300k–900k", TypicalPackSize = "1 lều hoặc Combo lều + bạt lót", MonthlyDemandSignal = "Chuẩn mực glamping tầm trung tại VN", EdgeOverUs = "Chống thấm thật, khung nhôm 7001 nhẹ bền", WeaknessToExploit = "Giá từ 1.1M trở lên, phụ kiện đèn/ghế giá cao hơn OEM" },
                    new() { CompetitorName = "Shop Lều Tự bung OEM Shopee", Channel = "Shopee / TikTok Shop", PriceRangeLabel = "Lều tự bung 220k–600k", TypicalPackSize = "Lều + cọc ghim + túi xách", MonthlyDemandSignal = "Bán mạnh dịp lễ 30/4, hè và cuối tuần", EdgeOverUs = "Giá rẻ dễ tiếp cận người đi picnic cuối tuần", WeaknessToExploit = "Lều 1 lớp thấm nước khi mưa lớn, sai kích thước thực tế" },
                    new() { CompetitorName = "OEM Đèn pin COB / IPX7", Channel = "Shopee / TikTok Shop", PriceRangeLabel = "USB 45k–90k · Cảm biến vẫy tay 120k–300k · Công suất lớn 350k–800k", TypicalPackSize = "Đèn + cáp Type-C + hộp", MonthlyDemandSignal = "Gọn nhẹ <0.3kg, dễ ghép combo đi phượt", EdgeOverUs = "Hook quay thử trong đêm tối cực hút view", WeaknessToExploit = "Pin ảo hết nhanh, cổng sạc không chống nước" }
                },
                new()
                {
                    new() { Complaint = "Lều 1 lớp bị thấm nước dột khi gặp mưa rào, kích thước chật hơn ảnh quảng cáo", FrequencyLabel = "Rất phổ biến (38% đánh giá 1–2★)", WinningCounterMove = "Đẩy Combo Dã ngoại (Lều 2 lớp/tự bung + Tấm tarp che mưa) kèm clip xịt nước áp lực thật" },
                    new() { Complaint = "Đèn pin đội đầu dung lượng pin ảo, sạc không vào điện hoặc rơi nhẹ bung nắp pin", FrequencyLabel = "Phổ biến (28% đánh giá 1–2★)", WinningCounterMove = "Ghi rõ mAh thật & thời gian sáng liên tục từng nấc sáng, dùng cổng Type-C có nắp cao su IPX6/7" },
                    new() { Complaint = "Ghế xếp/bàn dã ngoại mỏng, bung mối hàn hoặc gãy chốt nhựa khi ngồi >75kg", FrequencyLabel = "Thường gặp (21% đánh giá 1–2★)", WinningCounterMove = "Quay video người thật 85–90kg ngồi nhún test trực tiếp + khung ống thép/nhôm dày" }
                }
            ),
            ["Dụng cụ DIY & Sửa chữa"] = (
                new()
                {
                    new() { CompetitorName = "Dekton Chính Hãng", Channel = "Shopee / Đại lý dụng cụ VN", PriceRangeLabel = "Thân máy M21: 900k–1.3M · Full kit: 1.4M–1.9M", TypicalPackSize = "Thân máy hoặc Kit 1–2 pin", MonthlyDemandSignal = "Hệ sinh thái chân pin M21 phổ biến nhất thợ VN", EdgeOverUs = "Dùng chung pin Makita phổ thông, bảo hành tốt", WeaknessToExploit = "Giá thân máy cạnh tranh sát sườn, shop nhỏ lãi thấp nếu không bán kèm phụ kiện" },
                    new() { CompetitorName = "Hukan Official Store", Channel = "Shopee / TikTok Shop", PriceRangeLabel = "Series GC/G1: 380k–750k · Full bộ: 750k–1.4M", TypicalPackSize = "Full bộ kèm hộp nhựa & mũi khoan", MonthlyDemandSignal = "Mạnh phân khúc DIY gia đình & thợ mới", EdgeOverUs = "Giá mềm, motor không chổi than phổ cập", WeaknessToExploit = "Pin bộ theo máy dung lượng vừa phải, khách hay cần mua thêm bộ mũi khoan tốt" },
                    new() { CompetitorName = "Total & OEM Tua vít đa năng", Channel = "Shopee / TikTok Shop / Chợ Trời", PriceRangeLabel = "Khoan Total 500k–1.2M · Tua vít cơ 80k–250k · Điện 200k–600k", TypicalPackSize = "Bộ 24–115 chi tiết", MonthlyDemandSignal = "Hoàn COD cực thấp (<8%), bán đều quanh năm", EdgeOverUs = "Thương hiệu Total uy tín, giá bình dân", WeaknessToExploit = "Bộ tua vít OEM giá rẻ đầu bit thép mềm dễ toét cạnh ốc" }
                },
                new()
                {
                    new() { Complaint = "Đầu mũi vít/mũi khoan thép mềm dễ toét cạnh, pin yếu nhanh ngắt bảo vệ dòng", FrequencyLabel = "Rất phổ biến (36% đánh giá 1–2★)", WinningCounterMove = "Dùng thép S2/CR-V cứng >=60HRC + bán kèm bộ mũi khoan/vít dự phòng (biên gộp 40–60%)" },
                    new() { Complaint = "Giao thiếu chi tiết trong hộp đồ nghề hoặc hộp nhựa mỏng nứt vỡ khi ship nặng", FrequencyLabel = "Phổ biến (27% đánh giá 1–2★)", WinningCounterMove = "Cân trọng lượng hộp chuẩn + chèn mút giữ đầu bit chống bung lộn xộn khi vận chuyển" },
                    new() { Complaint = "Thông số lực siết (Nm) bị thổi phồng so với thực tế khi vặn ốc xe/tường bê tông", FrequencyLabel = "Thường gặp (22% đánh giá 1–2★)", WinningCounterMove = "Quay video test vặn thực tế trên gỗ/sắt/tường gạch 100% không cắt ghép" }
                }
            ),
            ["Thiết bị Livestream & Creator"] = (
                new()
                {
                    new() { CompetitorName = "Goojodoq / Boya / Ulanzi", Channel = "TikTok Shop / Shopee Mall", PriceRangeLabel = "Mic không dây 200k–750k · Đèn/Tripod 150k–650k", TypicalPackSize = "Hộp sạc 2 mic + đầu thu", MonthlyDemandSignal = "Nhu cầu creator & seller livestream tăng mạnh", EdgeOverUs = "Đã có tệp KOC review sẵn, giá dễ chốt", WeaknessToExploit = "Khách mới hay mua nhầm cổng Lightning/Type-C hoặc thiếu cáp OTG" },
                    new() { CompetitorName = "Xprinter (XP-420B) & HPRT (N41)", Channel = "Shopee / Nhà phân phối máy văn phòng", PriceRangeLabel = "Xprinter XP-420B: 1.45M–1.65M · HPRT N41: 1.35M–1.55M", TypicalPackSize = "Máy in + 1 cuộn giấy A6 + cáp USB/Bluetooth", MonthlyDemandSignal = "Nhu cầu shop TMĐT tự in đơn A6 tăng liên tục", EdgeOverUs = "Bảo hành 12 tháng sẵn kho HN/HCM, sỉ 1.1M–1.3M", WeaknessToExploit = "Khách mới lúng túng cài driver Mac/Win & hay mua nhầm bản chỉ USB vs Bluetooth" },
                    new() { CompetitorName = "Shop OEM Phụ kiện Studio", Channel = "Shopee / TikTok Shop", PriceRangeLabel = "Đèn ring/RGB 120k–450k · Tay kẹp 90k–300k", TypicalPackSize = "Combo kẹp bàn + đèn + mic", MonthlyDemandSignal = "Dễ up-sell thành bộ starter kit cho người mới", EdgeOverUs = "Giá vốn OEM rẻ, dễ tùy biến bộ kit", WeaknessToExploit = "Chân kẹp yếu gục khi gắn điện thoại nặng, âm thanh mic bị rè nhiễu nền" }
                },
                new()
                {
                    new() { Complaint = "Mua nhầm chân cắm (iPhone Lightning vs Type-C iPhone 15+/Android) hoặc không thu được trên app camera mặc định", FrequencyLabel = "Rất phổ biến (39% đánh giá 1–2★)", WinningCounterMove = "Tạo phân loại đầu cắm kèm icon rõ + tặng đầu chuyển OTG & thẻ hướng dẫn bật OTG trên Android" },
                    new() { Complaint = "Mic không dây bị rè sóng, mất tiếng khi đi xa >5m hoặc pin hộp sạc tụt nhanh", FrequencyLabel = "Phổ biến (29% đánh giá 1–2★)", WinningCounterMove = "Test thu âm ngoài trời gió/xe cộ thực tế + tặng bông lọc gió (deadcat) & bảo hành 1 đổi 1" },
                    new() { Complaint = "Máy in nhiệt kẹt giấy, mờ nét hoặc không biết cài driver trên MacBook/điện thoại", FrequencyLabel = "Thường gặp (20% đánh giá 1–2★)", WinningCounterMove = "Dán QR video cài driver 60 giây + tặng 1 cuộn giấy nhiệt A6 500 tem" }
                }
            ),
            ["Quà tặng Doanh nghiệp B2B"] = (
                new()
                {
                    new() { CompetitorName = "Quà Tặng 3A / Cao Minh / Hưng Việt Mỹ", Channel = "Website B2B / Zalo / Đấu thầu DN", PriceRangeLabel = "Bình LocknLock khắc logo: 220k–450k · Set sổ+bút: 100k–250k · Giftset: 250k–700k+", TypicalPackSize = "MOQ 30–100+ bộ kèm hộp âm dương", MonthlyDemandSignal = "Đơn hàng B2B giá trị lớn quanh năm (sự kiện, lễ Tết)", EdgeOverUs = "Quy trình hợp đồng, xuất HĐĐT VAT & xưởng in ấn sẵn có", WeaknessToExploit = "Đơn gấp <100 bộ hay báo giá cao hoặc thời gian duyệt mẫu chậm" },
                    new() { CompetitorName = "iGift / SaigonGift / Thắng Lợi / Viva", Channel = "B2B Doanh nghiệp / Search Google", PriceRangeLabel = "Sạc dự phòng in logo 120k–300k · Dù ngược 80k–180k", TypicalPackSize = "MOQ 50–500 bộ", MonthlyDemandSignal = "Tập trung tệp khách doanh nghiệp vừa & lớn", EdgeOverUs = "Đa dạng mẫu giftset phối sẵn 3–4 món", WeaknessToExploit = "Phôi sạc dự phòng giá rẻ hay dùng pin kém chất lượng nếu khách ép giá" },
                    new() { CompetitorName = "Xưởng Gia Công Phôi HN/HCM (1688 nhập sỉ)", Channel = "Tổng kho / Zalo B2B", PriceRangeLabel = "Phôi sổ 35k–90k · Bút kim loại 15k–45k · Bình 304: 45k–90k (1688)", TypicalPackSize = "Lô 100–500 bộ", MonthlyDemandSignal = "Lãi tuyệt đối lớn nhất nhờ 0% phí sàn & 0% bom COD", EdgeOverUs = "Chủ động trữ phôi trơn tại kho VN giao gấp 3–5 ngày", WeaknessToExploit = "Thiếu chứng từ chính ngạch sẽ không xuất được HĐĐT VAT cho doanh nghiệp" }
                },
                new()
                {
                    new() { Complaint = "In lụa logo trên bình sơn tĩnh điện dễ bong tróc; bình 'đổ mồ hôi', rỉ nước nắp", FrequencyLabel = "Rất phổ biến (40% khiếu nại B2B)", WinningCounterMove = "Dùng ruột SUS304 test giữ nhiệt thật + khắc laser vĩnh cửu thay vì in lụa rẻ tiền" },
                    new() { Complaint = "Sai mã màu Pantone nhận diện thương hiệu hoặc trễ tiến độ khai mạc sự kiện", FrequencyLabel = "Phổ biến (33% khiếu nại B2B)", WinningCounterMove = "Quy trình Mockup 2D + làm mẫu thật (Sample) ký duyệt trước khi chạy hàng loạt; trữ sẵn phôi tại VN" },
                    new() { Complaint = "Hộp quà âm dương móp góc khi ship tỉnh; pin dự phòng quà tặng phồng sau vài tháng lưu kho", FrequencyLabel = "Thường gặp (22% khiếu nại B2B)", WinningCounterMove = "Hộp lót mút EVA dày + màng co từng hộp; dùng sạc có chứng nhận CR & bảo hành DN 12 tháng" }
                }
            ),
            ["Đồ chơi Giáo dục & STEM"] = (
                new()
                {
                    new() { CompetitorName = "KidsPlaza / Con Cưng / Gian hàng Mall", Channel = "Shopee Mall / Tiki Trading / Chuỗi Mẹ & Bé", PriceRangeLabel = "Montessori gỗ 50k–600k · Bộ STEM 180k–450k", TypicalPackSize = "Combo theo độ tuổi 0–3T / 3–6T+", MonthlyDemandSignal = "Phụ huynh chi tiêu ổn định cho đồ chơi tránh màn hình", EdgeOverUs = "Đủ tem CR QCVN 3:2019/BKHCN, phụ huynh an tâm mua", WeaknessToExploit = "Giá bán tại chuỗi cao, ít dòng STEM mạch điện/kính hiển vi mới từ 1688" },
                    new() { CompetitorName = "Mideer / Xiaomi / Shop STEM TikTok", Channel = "TikTok Shop / Shopee", PriceRangeLabel = "150k–450k/bộ", TypicalPackSize = "1 bộ thí nghiệm hoặc Combo 2–3 chủ đề", MonthlyDemandSignal = "Video cha mẹ chơi cùng con dễ viral chạy Ads", EdgeOverUs = "Bao bì đẹp, hướng dẫn trực quan", WeaknessToExploit = "Nhiều shop nhập lẻ chỉ có tờ HDSD tiếng Trung khiến khách bỏ cuộc" },
                    new() { CompetitorName = "Shop Đồ chơi OEM Chợ Đồng Xuân/Kim Biên", Channel = "Shopee Shop Thường", PriceRangeLabel = "50k–180k/bộ", TypicalPackSize = "Đơn lẻ túi OPP/hộp mỏng", MonthlyDemandSignal = "Cạnh tranh giá rẻ", EdgeOverUs = "Giá nhập rẻ", WeaknessToExploit = "Hay thiếu mảnh ghép, gỗ dăm xước tay trẻ & thiếu tem CR" }
                },
                new()
                {
                    new() { Complaint = "Thiếu 1–2 mảnh ghép/ốc vít nhỏ hoặc tờ hướng dẫn toàn tiếng Trung không lắp được", FrequencyLabel = "Rất phổ biến (43% đánh giá 1–2★)", WinningCounterMove = "Kẹp tờ HDSD tiếng Việt in màu A5 + QR video lắp từng bước + cân kiểm tra đủ linh kiện trước đóng gói" },
                    new() { Complaint = "Gỗ ép có dăm xước, cạnh sắc hoặc mùi sơn hóa chất nồng", FrequencyLabel = "Phổ biến (28% đánh giá 1–2★)", WinningCounterMove = "Chọn xưởng có chứng nhận sơn gốc nước an toàn & đạt chuẩn CR QCVN 3:2019/BKHCN" },
                    new() { Complaint = "Hộp giấy mỏng bẹp nát khi giao, khách mua làm quà tặng sinh nhật không tặng được", FrequencyLabel = "Thường gặp (20% đánh giá 1–2★)", WinningCounterMove = "Bọc thêm hộp carton ngoài chống móp + tặng túi quà/thiệp chúc mừng" }
                }
            )
        };

    private static readonly List<KeywordRule> KeywordRules = new()
    {
        new(new[] { "bút", "pen", "ngòi", "0.5mm" }, "Vật dụng văn phòng",
            new()
            {
                new() { CompetitorName = "Thiên Long Official Store (TL-027)", Channel = "Shopee Mall / Tiki / Lazada", PriceRangeLabel = "Lẻ 3.500–5.000đ/cây · Hộp 20: 60.000–85.000đ", TypicalPackSize = "Hộp 20 cây (3.000–4.200đ/cây)", MonthlyDemandSignal = "Hàng chục nghìn hộp/tháng toàn quốc", EdgeOverUs = "Thương hiệu quốc dân, sỉ thùng Đồng Xuân 3.000–3.800đ/cây", WeaknessToExploit = "Đơn lẻ <35k lỗ phí hạ tầng 3.000đ; chỉ thắng nếu đóng Hộp 20–24 cây + sổ/ngòi" },
                new() { CompetitorName = "Deli Official Store (G08 / EG08)", Channel = "Shopee Mall / TikTok Shop", PriceRangeLabel = "Lẻ 5.000–10.000đ · Hộp 12: 45.000–65.000đ (Sale 35–45k)", TypicalPackSize = "Hộp 12 cây + ngòi", MonthlyDemandSignal = "Top đầu bút gel học sinh/sinh viên", EdgeOverUs = "Thiết kế trẻ trung, trợ giá Mega Sale sâu", WeaknessToExploit = "Hàng tồn kho hay khô mực, khách phàn nàn đứt nét" },
                new() { CompetitorName = "M&G Official Store", Channel = "Shopee / TikTok Shop / Lazada", PriceRangeLabel = "Lẻ 3.000–15.000đ · Hộp 12–20: 35.000–120.000đ", TypicalPackSize = "Hộp 12–20 cây", MonthlyDemandSignal = "Ổn định phân khúc VPP giá rẻ", EdgeOverUs = "Giá xưởng 1688 0.8–2.5 RMB rất cạnh tranh", WeaknessToExploit = "Hàng trôi nổi không tem phụ NĐ 43, dễ bị đánh giá tồn kho cũ" }
            },
            CategoryCompetitorDefaults["Vật dụng văn phòng"].PainPoints),

        new(new[] { "sổ", "planner", "notebook" }, "Vật dụng văn phòng",
            new()
            {
                new() { CompetitorName = "Deli / Hồng Hà / Thiên Long", Channel = "Shopee Mall / Tiki", PriceRangeLabel = "35.000–150.000đ/cuốn (A5/B5)", TypicalPackSize = "1 cuốn hoặc Set Sổ + Bút", MonthlyDemandSignal = "Tăng mạnh Q1 & Q3 tựu trường", EdgeOverUs = "Phân phối chính hãng rộng rãi", WeaknessToExploit = "Giấy dòng phổ thông <80gsm hay thấm mực bút gel" },
                new() { CompetitorName = "Quà Tặng 3A / Cao Minh / iGift (B2B)", Channel = "B2B Doanh nghiệp", PriceRangeLabel = "Sổ da 60k–150k · Set Sổ+Bút hộp quà 100k–250k", TypicalPackSize = "MOQ 50–500 set in/ép kim logo", MonthlyDemandSignal = "Đơn B2B doanh nghiệp cuối năm & onboarding", EdgeOverUs = "Xuất HĐĐT VAT, ép nhũ logo nhanh", WeaknessToExploit = "Đơn gấp <100 bộ leadtime lâu nếu chưa trữ sẵn phôi" },
                new() { CompetitorName = "Shop Stationery TikTok Shop", Channel = "TikTok Shop / Shopee", PriceRangeLabel = "45.000–120.000đ", TypicalPackSize = "Combo Sổ + Bút + Sticker/Washi", MonthlyDemandSignal = "Chốt đơn tốt qua video aesthetic học tập", EdgeOverUs = "Hình ảnh bắt mắt giới trẻ", WeaknessToExploit = "Bìa PU mỏng dễ trầy góc nếu không đóng hộp" }
            },
            CategoryCompetitorDefaults["Vật dụng văn phòng"].PainPoints),

        new(new[] { "lightbar", "đèn treo màn hình", "treo màn" }, "Smart Home & Decor",
            new()
            {
                new() { CompetitorName = "Xiaomi Mijia Monitor Light Bar", Channel = "Shopee Mall / CellphoneS / TikTok", PriceRangeLabel = "650.000–950.000đ (CRI Ra95, núm 2.4GHz)", TypicalPackSize = "1 đèn + núm xoay không dây", MonthlyDemandSignal = "Chuẩn mực phân khúc cận cao cấp", EdgeOverUs = "Thương hiệu Xiaomi, hoàn thiện nhôm CNC cao cấp", WeaknessToExploit = "Giá >700k hơi cao với sinh viên/dev mới -> OEM 389k–449k chốt dễ hơn" },
                new() { CompetitorName = "Baseus i-Wok Series (1/2/3 Pro)", Channel = "Shopee Mall / TikTok Shop", PriceRangeLabel = "350.000–750.000đ", TypicalPackSize = "1 thanh đèn cảm ứng", MonthlyDemandSignal = "Bán chạy top đầu phân khúc 350k–550k", EdgeOverUs = "Brand phụ kiện quen thuộc, nhiều phiên bản", WeaknessToExploit = "Bản i-Wok thường không có núm xoay không dây rời trên bàn" },
                new() { CompetitorName = "Shop OEM Desk Setup Shopee", Channel = "Shopee / TikTok Shop", PriceRangeLabel = "180.000–350.000đ (nút bấm 3 chế độ)", TypicalPackSize = "Đèn lẻ hoặc Combo lót bàn", MonthlyDemandSignal = "Cạnh tranh mạnh ở phân khúc <250k", EdgeOverUs = "Giá rẻ dễ tiếp cận", WeaknessToExploit = "Ngàm kẹp lỏng dễ xước viền màn hình, ánh sáng hắt gây lóa" }
            },
            CategoryCompetitorDefaults["Smart Home & Decor"].PainPoints),

        new(new[] { "pegboard", "bảng treo" }, "Smart Home & Decor",
            new()
            {
                new() { CompetitorName = "IKEA Skadis (Xách tay Thái/Sing)", Channel = "Shopee / Order Decor", PriceRangeLabel = "250.000–600.000đ (lẻ) · 600.000–1.500.000đ (full phụ kiện)", TypicalPackSize = "1 tấm + mua rời móc treo", MonthlyDemandSignal = "Tệp khách setup tối giản ưa chuộng", EdgeOverUs = "Chuẩn kích thước & sơn tĩnh điện IKEA", WeaknessToExploit = "IKEA chưa mở retail chính thức tại VN, giá phụ kiện rời rất đắt" },
                new() { CompetitorName = "Shop Pegboard Thép OEM Shopee", Channel = "Shopee / TikTok Shop", PriceRangeLabel = "80.000–250.000đ (nhỏ/trung) · 300.000–700.000đ (lớn)", TypicalPackSize = "Combo bảng + móc cơ bản", MonthlyDemandSignal = "Sản lượng lớn trên TikTok video setup", EdgeOverUs = "Giá rẻ hơn IKEA 50–60%", WeaknessToExploit = "Hay móp góc khi giao & thiếu ngàm kẹp bàn (bắt khách khoan tường)" },
                new() { CompetitorName = "HyperWork / Epione Setup", Channel = "ThinkPro / GearVN / Shopee", PriceRangeLabel = "350.000–850.000đ", TypicalPackSize = "Full bộ kẹp cạnh bàn không khoan", MonthlyDemandSignal = "Khách văn phòng sẵn sàng chi tiền tiện lợi", EdgeOverUs = "Thiết kế kẹp bàn chắc chắn", WeaknessToExploit = "Giá cao, ít mẫu kích thước nhỏ gọn" }
            },
            CategoryCompetitorDefaults["Smart Home & Decor"].PainPoints),

        new(new[] { "ghế công thái học", "ghế ergonomic" }, "Smart Home & Decor",
            new()
            {
                new() { CompetitorName = "Sihoo Official (M18 / M57)", Channel = "TechSpace / Ergohome / CellphoneS / ThinkPro", PriceRangeLabel = "2.200.000–3.300.000đ", TypicalPackSize = "1 ghế nguyên thùng (tự lắp)", MonthlyDemandSignal = "Ghế công thái học bán chạy nhất VN phân khúc 2–3.5M", EdgeOverUs = "Thương hiệu uy tín, bảo hành 3 năm", WeaknessToExploit = "Trọng lượng nặng cước cao, ít tùy biến giá rẻ <1.8M" },
                new() { CompetitorName = "HyperWork / Epione", Channel = "GearVN / ThinkPro / Shopee Mall", PriceRangeLabel = "3.000.000–7.000.000đ+", TypicalPackSize = "1 ghế bảo hành tận nơi", MonthlyDemandSignal = "Dẫn đầu phân khúc cao cấp", EdgeOverUs = "Showroom trải nghiệm, dịch vụ sau bán tốt", WeaknessToExploit = "Giá cao với sinh viên & nhân viên mới" },
                new() { CompetitorName = "Shop Ghế OEM Chiết Giang/Quảng Đông", Channel = "Shopee / TikTok Shop", PriceRangeLabel = "1.200.000–2.500.000đ", TypicalPackSize = "1 ghế + bộ phụ kiện", MonthlyDemandSignal = "Cạnh tranh mạnh nhờ giá mềm", EdgeOverUs = "Giá 1688 180–450 tệ biên rộng nếu đi cont", WeaknessToExploit = "Hay thiếu ốc, nhựa tái chế ọp ẹp & lưới nhanh chùng" }
            },
            CategoryCompetitorDefaults["Smart Home & Decor"].PainPoints),

        new(new[] { "giá đỡ", "kệ màn hình", "stand", "riser" }, "Vật dụng văn phòng",
            new()
            {
                new() { CompetitorName = "HyperWork / Epione", Channel = "Shopee Mall / ThinkPro / GearVN", PriceRangeLabel = "180.000–350.000đ (Giá đỡ nặng/Kệ)", TypicalPackSize = "1 sản phẩm đóng hộp", MonthlyDemandSignal = "Ưa chuộng bởi dân dev/văn phòng", EdgeOverUs = "Hoàn thiện CNC đẹp, thương hiệu uy tín", WeaknessToExploit = "Giá gấp 2–2.5x hàng OEM cùng chất liệu hợp kim" },
                new() { CompetitorName = "Baseus / Ugreen Ergonomic", Channel = "Shopee Mall / TikTok Shop", PriceRangeLabel = "150.000–350.000đ", TypicalPackSize = "Đơn lẻ hoặc Combo bàn phím/giá đỡ", MonthlyDemandSignal = "Bán đều quanh năm", EdgeOverUs = "Review cao, bảo hành Mall", WeaknessToExploit = "Ít biến thể tích hợp khay đi dây hoặc ngăn kéo" },
                new() { CompetitorName = "Shop OEM Nhôm / MDF Shopee", Channel = "Shopee / TikTok Shop", PriceRangeLabel = "Giá đỡ 45k–150k · Kệ MDF 50k–180k", TypicalPackSize = "1 sản phẩm", MonthlyDemandSignal = "Phân khúc giá rẻ chạy lượng lớn", EdgeOverUs = "Giá rất rẻ", WeaknessToExploit = "Hợp kim mỏng rung lắc khi gõ phím; kệ MDF dễ mẻ góc & thiếu ốc" }
            },
            CategoryCompetitorDefaults["Vật dụng văn phòng"].PainPoints),

        new(new[] { "sạc", "gan", "cáp", "qi2", "dự phòng" }, "Công nghệ & Desk Setup",
            CategoryCompetitorDefaults["Công nghệ & Desk Setup"].Competitors,
            CategoryCompetitorDefaults["Công nghệ & Desk Setup"].PainPoints),

        new(new[] { "quạt", "fan" }, "Công nghệ & Desk Setup",
            new()
            {
                new() { CompetitorName = "Jisulife Official Store", Channel = "Shopee Mall / TikTok Shop", PriceRangeLabel = "Life 7: 380k–430k · Ultra 1/2: 600k–800k (Basic 180k–350k)", TypicalPackSize = "1 quạt + dây sạc + dây đeo", MonthlyDemandSignal = "Top 1 doanh số quạt cầm tay mùa nóng", EdgeOverUs = "Pin 5000mAh thật, thiết kế đẹp, KOC phủ dày", WeaknessToExploit = "Giá từ 380k–800k cao với học sinh/sinh viên" },
                new() { CompetitorName = "Goojodoq Official Store", Channel = "TikTok Shop / Shopee Mall", PriceRangeLabel = "GFS003/009 100–199 cấp: 110.000–330.000đ", TypicalPackSize = "1 quạt turbo + màn LED", MonthlyDemandSignal = "Chốt đơn khủng trên TikTok Live", EdgeOverUs = "Giá dễ tiếp cận, LED hiển thị 100 cấp gió bắt mắt", WeaknessToExploit = "Pin tụt nhanh ở nấc gió cao & tiếng ồn lớn" },
                new() { CompetitorName = "Tổng kho Chợ Nhật Tảo / Chợ Trời", Channel = "Shopee Shop Thường / Sỉ", PriceRangeLabel = "70.000–150.000đ", TypicalPackSize = "Lô 10–50 cái", MonthlyDemandSignal = "Xả hàng mùa hè cực nhanh", EdgeOverUs = "Sẵn hàng giao 24h", WeaknessToExploit = "Không có tem hợp quy CR pin lithium (QCVN 101), hay hỏng nút nguồn" }
            },
            CategoryCompetitorDefaults["Công nghệ & Desk Setup"].PainPoints),

        new(new[] { "bơm lốp", "inflator" }, "Phụ kiện Ô tô & Du lịch",
            new()
            {
                new() { CompetitorName = "70mai Official Store (TP03 / TP07)", Channel = "Shopee Mall / TikTok / Gara", PriceRangeLabel = "TP03 có dây: 800k–1.1M · TP07/TP10 không dây: 1.1M–1.35M", TypicalPackSize = "1 bơm + 3 đầu vòi", MonthlyDemandSignal = "Chuẩn mực bơm lốp ô tô bán chạy nhất VN", EdgeOverUs = "Độ bền cao, đồng hồ áp suất chuẩn", WeaknessToExploit = "Chưa kèm cầu chì 15A dự phòng & đầu van vặn ren dễ nóng tay" },
                new() { CompetitorName = "Xiaomi Mijia Gen 2", Channel = "Shopee Mall / Cửa hàng Mi", PriceRangeLabel = "1.150.000–1.300.000đ", TypicalPackSize = "1 bơm không dây nhỏ gọn", MonthlyDemandSignal = "Ưa chuộng cho cả xe máy & ô tô", EdgeOverUs = "Nhỏ gọn, thương hiệu mạnh", WeaknessToExploit = "Giá >1.15M, bơm 4 bánh ô tô liên tiếp hơi lâu" },
                new() { CompetitorName = "Baseus EnergyPump", Channel = "Shopee Mall / TikTok Shop", PriceRangeLabel = "600.000–950.000đ", TypicalPackSize = "1 bơm + cáp sạc", MonthlyDemandSignal = "Cạnh tranh mạnh phân khúc 600–900k", EdgeOverUs = "Thiết kế đẹp, giá mềm hơn 70mai", WeaknessToExploit = "Dây bơm ngắn, nhiệt tỏa cao khi bơm lốp SUV" }
            },
            CategoryCompetitorDefaults["Phụ kiện Ô tô & Du lịch"].PainPoints),

        new(new[] { "camera", "hành trình", "dashcam" }, "Phụ kiện Ô tô & Du lịch",
            new()
            {
                new() { CompetitorName = "70mai Official Store (M300–A810)", Channel = "Shopee Mall / TikTok / Gara", PriceRangeLabel = "M300/M500: 900k–1.8M · A500s/A810 4K: 2.2M–6.0M+", TypicalPackSize = "Cam (chưa kèm thẻ nhớ)", MonthlyDemandSignal = "Top 1 thị phần cam hành trình online VN", EdgeOverUs = "Cảm biến Sony Starvis, ADAS, app ổn định", WeaknessToExploit = "Không tặng thẻ nhớ Endurance -> khách tự mua thẻ rẻ bị lỗi 1★" },
                new() { CompetitorName = "Vietmap Official Store", Channel = "Shopee Mall / Gara toàn quốc", PriceRangeLabel = "C61 Pro: 2.5M–3.8M · SpeedMap M1: 4.0M–6.5M+", TypicalPackSize = "Cam + Vietmap Live", MonthlyDemandSignal = "Mạnh nhất phân khúc cảnh báo phạt nguội", EdgeOverUs = "Cảnh báo tốc độ giao thông VN chính xác", WeaknessToExploit = "Giá quá cao với xe dịch vụ/xe cỏ ngân sách 1–1.8M" },
                new() { CompetitorName = "OEM Thâm Quyến (Siêu tụ điện)", Channel = "Shopee / TikTok Shop", PriceRangeLabel = "650.000–1.400.000đ", TypicalPackSize = "Combo Cam + Thẻ 64GB U3 + Phim tĩnh điện", MonthlyDemandSignal = "Phí sàn Shopee Ô tô chỉ ~3.5%+6% -> lãi tốt", EdgeOverUs = "Có thể dùng siêu tụ chống phồng pin mùa hè", WeaknessToExploit = "Cần kiểm định ICT (QCVN 54/BTTTT) nếu tích hợp Wi-Fi/4G" }
            },
            CategoryCompetitorDefaults["Phụ kiện Ô tô & Du lịch"].PainPoints),

        new(new[] { "bình giữ nhiệt", "cốc giữ nhiệt", "thermos" }, "Gia dụng thông minh",
            new()
            {
                new() { CompetitorName = "LocknLock Official Store", Channel = "Shopee Mall / Lazada / Tiki", PriceRangeLabel = "Ecook/Energetic 300–750ml: 150k–350k · Cao cấp 400k–700k", TypicalPackSize = "1 bình (hoặc phân phối B2B khắc logo 220k–450k)", MonthlyDemandSignal = "Bán chạy số 1 ngành bình giữ nhiệt", EdgeOverUs = "Uy tín chất liệu inox 304, ron kín", WeaknessToExploit = "Giá lẻ gấp 3–4x phôi 304 trên 1688 (28k–90k)" },
                new() { CompetitorName = "Elmich & Inochi Official", Channel = "Shopee Mall / Siêu thị", PriceRangeLabel = "Elmich 120k–350k · Inochi 80k–200k", TypicalPackSize = "1 bình hoặc Combo cọ rửa", MonthlyDemandSignal = "Ổn định quanh năm & mùa tựu trường", EdgeOverUs = "Bảo hành rõ ràng, chuẩn an toàn thực phẩm", WeaknessToExploit = "Ít phụ kiện đi kèm (đế silicon chống móp, cọ bình)" },
                new() { CompetitorName = "Quà Tặng 3A / Cao Minh / Hưng Việt Mỹ (B2B)", Channel = "Zalo B2B / Doanh nghiệp", PriceRangeLabel = "220.000–450.000đ (đã gồm hộp + khắc laser)", TypicalPackSize = "MOQ 30–100+ bình", MonthlyDemandSignal = "Nhu cầu quà tặng sự kiện doanh nghiệp cực lớn", EdgeOverUs = "Xuất HĐĐT VAT, giữ sẵn phôi khắc nhanh", WeaknessToExploit = "In lụa rẻ tiền hay bong sơn nếu không dùng khắc laser" }
            },
            CategoryCompetitorDefaults["Gia dụng thông minh"].PainPoints),

        new(new[] { "máy xay", "ép chậm", "hộp", "lau nhà", "kệ gia vị" }, "Gia dụng thông minh",
            CategoryCompetitorDefaults["Gia dụng thông minh"].Competitors,
            CategoryCompetitorDefaults["Gia dụng thông minh"].PainPoints),

        new(new[] { "tăm nước", "rửa mặt", "lược điện", "gương led", "bông tẩy trang" }, "Chăm sóc cá nhân",
            CategoryCompetitorDefaults["Chăm sóc cá nhân"].Competitors,
            CategoryCompetitorDefaults["Chăm sóc cá nhân"].PainPoints),

        new(new[] { "hâm sữa", "bình sữa", "xe đẩy", "bỉm sữa", "montessori" }, "Mẹ & Bé",
            CategoryCompetitorDefaults["Mẹ & Bé"].Competitors,
            CategoryCompetitorDefaults["Mẹ & Bé"].PainPoints),

        new(new[] { "cát mèo", "thú cưng", "cho ăn", "lọc nước", "trụ cào", "lược hơi nước" }, "Thú cưng & Học tập",
            CategoryCompetitorDefaults["Thú cưng & Học tập"].Competitors,
            CategoryCompetitorDefaults["Thú cưng & Học tập"].PainPoints),

        new(new[] { "pickleball", "yoga", "kháng lực", "gối", "massage", "cân", "huyết áp", "chống gù" }, "Sức khỏe & Thể thao",
            CategoryCompetitorDefaults["Sức khỏe & Thể thao"].Competitors,
            CategoryCompetitorDefaults["Sức khỏe & Thể thao"].PainPoints),

        new(new[] { "lều", "cắm trại", "đèn pin", "outdoor" }, "Cắm trại & Outdoor",
            CategoryCompetitorDefaults["Cắm trại & Outdoor"].Competitors,
            CategoryCompetitorDefaults["Cắm trại & Outdoor"].PainPoints),

        new(new[] { "kính", "ví", "tất", "mũ", "dây đồng hồ" }, "Thời trang & Phụ kiện (Không size)",
            CategoryCompetitorDefaults["Thời trang & Phụ kiện (Không size)"].Competitors,
            CategoryCompetitorDefaults["Thời trang & Phụ kiện (Không size)"].PainPoints),

        new(new[] { "khoan", "vít", "diy", "cắt", "sửa chữa", "laser" }, "Dụng cụ DIY & Sửa chữa",
            CategoryCompetitorDefaults["Dụng cụ DIY & Sửa chữa"].Competitors,
            CategoryCompetitorDefaults["Dụng cụ DIY & Sửa chữa"].PainPoints),

        new(new[] { "micro", "livestream", "ring", "creator", "máy in" }, "Thiết bị Livestream & Creator",
            CategoryCompetitorDefaults["Thiết bị Livestream & Creator"].Competitors,
            CategoryCompetitorDefaults["Thiết bị Livestream & Creator"].PainPoints),

        new(new[] { "stem", "giáo dục", "lắp ráp", "kính hiển vi" }, "Đồ chơi Giáo dục & STEM",
            CategoryCompetitorDefaults["Đồ chơi Giáo dục & STEM"].Competitors,
            CategoryCompetitorDefaults["Đồ chơi Giáo dục & STEM"].PainPoints)
    };

    public void EnrichOffer(SupplierOffer offer, SupplierOfferEvaluatedDto dto, SourcingEvalOptions opt)
    {
        var strengths = new List<string>();
        var weaknesses = new List<string>();

        if (!offer.IsRedOceanTrap && dto.NetMarginPct >= 22m)
        {
            strengths.Add($"Biên lãi ròng cao ({dto.NetMarginPct:0.0}% ~ {dto.NetProfitVnd:N0}đ/đơn), dư địa scale Ads & Affiliate thoải mái.");
        }
        else if (!offer.IsRedOceanTrap && dto.NetMarginPct >= 15m)
        {
            strengths.Add($"Đạt chuẩn sống còn VN: biên ròng {dto.NetMarginPct:0.0}% với hệ số giá bán/giá vốn x{dto.PriceMultiple:0.00}.");
        }
        else if (!offer.IsRedOceanTrap)
        {
            strengths.Add($"Chênh lệch bán lẻ {dto.MarketGapVnd:N0}đ; chuyển lô >500kg giảm giá vốn từ {dto.LandedCostRetailVnd:N0}đ xuống {dto.LandedCostBulkVnd:N0}đ.");
        }

        if (offer.WeightKg <= 0.35m)
        {
            strengths.Add($"Trọng lượng gọn nhẹ ({offer.WeightKg:0.##}kg), cước quốc tế thấp ({(offer.WeightKg * 26000m):N0}đ/sp lẻ) và dễ đóng gói.");
        }
        else
        {
            strengths.Add($"Định giá bán {dto.TargetSalePriceVnd:N0}đ đủ gánh cước cân nặng ({offer.WeightKg:0.##}kg) khi gom lô 18k/kg.");
        }

        if (offer.TrustScore >= 4.7m || offer.RepeatBuyerRatePct >= 30m)
        {
            strengths.Add($"Nguồn {offer.BadgeTier} uy tín {offer.TrustScore:0.0}★ ({offer.YearsInBusiness} năm), tỷ lệ khách quay lại {offer.RepeatBuyerRatePct:0}%.");
        }
        else
        {
            strengths.Add($"MOQ thấp ({offer.Moq} cái), thuận tiện nhập lô mẫu ({dto.SampleOrderQtyUsed} sp) kiểm định trong 7 ngày.");
        }

        if (!string.IsNullOrWhiteSpace(offer.ComboIdea))
        {
            strengths.Add($"Tiềm năng tăng AOV: {Truncate(offer.ComboIdea, 115)}");
        }

        if (offer.IsRedOceanTrap)
        {
            weaknesses.Add("Cảnh báo Bẫy Đại Dương Đỏ: giá bán lẻ 1 đơn vị bị phí hạ tầng 3.000đ + tổng kho phá giá ăn mòn biên lãi.");
        }

        if (dto.NetMarginPct < 15m)
        {
            weaknesses.Add($"Biên ròng hiện tại ({dto.NetMarginPct:0.0}%) dưới ngưỡng an toàn 15%; rủi ro lỗ nếu chi phí Ads hoặc hoàn tăng nhẹ.");
        }

        weaknesses.Add($"Áp lực hoàn COD {opt.ReturnRatePct:0}% làm hao hụt bình quân {dto.ReturnLossPerOrderVnd:N0}đ/đơn (phí sàn {dto.PlatformFeePctApplied:0.#}% + {dto.FixedOrderFeeVnd:N0}đ/đơn).");

        if (offer.WeightKg >= 0.60m)
        {
            weaknesses.Add($"Khối lượng {offer.WeightKg:0.##}kg dễ bị tính cân quy đổi thể tích (D×R×C/6000) nếu đi line nhanh.");
        }

        if (offer.Category.Contains("Công nghệ", StringComparison.OrdinalIgnoreCase) ||
            offer.Category.Contains("Livestream", StringComparison.OrdinalIgnoreCase) ||
            offer.Category.Contains("Smart Home", StringComparison.OrdinalIgnoreCase))
        {
            weaknesses.Add("Sản phẩm điện tử/pin cần kiểm tra CR (QCVN 101/4/9) & test QC 100% tránh đánh giá 1–2★.");
        }
        else if (offer.Category.Contains("Mẹ & Bé", StringComparison.OrdinalIgnoreCase) ||
                 offer.Category.Contains("Chăm sóc cá nhân", StringComparison.OrdinalIgnoreCase))
        {
            weaknesses.Add("Nhóm tiếp xúc cơ thể đòi hỏi tem phụ NĐ 43, BPA-free / công bố sản phẩm và chống hở ron sạc.");
        }
        else if (offer.Category.Contains("Thời trang", StringComparison.OrdinalIgnoreCase))
        {
            weaknesses.Add("Tỷ lệ hoàn ngành Thời trang thực tế 15–35%; cần bảng quy đổi mm/size và bật PiShip (2k/đơn).");
        }
        else if (offer.Category.Contains("Cắm trại", StringComparison.OrdinalIgnoreCase) ||
                 offer.Category.Contains("Thể thao", StringComparison.OrdinalIgnoreCase))
        {
            weaknesses.Add("Nhu cầu mang tính mùa vụ/thời điểm, cần kiểm soát tồn kho cuối mùa và độ bền khớp nối.");
        }
        else if (offer.Category.Contains("B2B", StringComparison.OrdinalIgnoreCase) ||
                 offer.Category.Contains("văn phòng", StringComparison.OrdinalIgnoreCase))
        {
            weaknesses.Add("Đơn lẻ giá trị thấp (<35k) bị phí hạ tầng 3.000đ + 2.000đ đóng gói nuốt trọn lãi; bắt buộc đóng Combo/Hộp.");
        }
        else
        {
            weaknesses.Add("Đối thủ trên Shopee/TikTok dễ sao chép ảnh; cần hộp/tem riêng NĐ 43 + QR hướng dẫn để giữ giá.");
        }

        if (offer.Moq >= 20)
        {
            weaknesses.Add($"MOQ từ {offer.Moq} cái đòi hỏi chia phí ship nội địa TQ ({offer.DomesticCnShipCny:0.##}¥) theo lô {dto.SampleOrderQtyUsed}–{Math.Max(offer.Moq, 200)} cái.");
        }
        else if (string.Equals(offer.SourcePlatform, "1688", StringComparison.OrdinalIgnoreCase))
        {
            weaknesses.Add("Thời gian nhập hàng từ 1688 mất 5–10 ngày (HN 2–5d, HCM 5–10d); cần đặt gối đầu trước 14 ngày.");
        }

        dto.Strengths = strengths.Take(4).ToList();
        dto.Weaknesses = weaknesses.Take(4).ToList();
        dto.BestPlatforms = DetermineBestPlatforms(offer, dto);
        dto.PlatformBenchmarks = BuildPlatformBenchmarks(offer, dto, opt);
        dto.MultiAngle = BuildMultiAngleAnalysis(offer, dto, opt);
    }

    public (string MatchedCategory, List<CompetitorBenchmarkDto> Competitors, ComplianceOpsPerspectiveDto MarketBaseline, List<ExternalSearchLinkDto> SearchLinks)
        BuildProbeBaseline(string query, string? category)
    {
        var cleanQuery = (query ?? string.Empty).Trim();
        var matchedRule = FindKeywordRule(cleanQuery);

        string resolvedCategory;
        var trimmedCat = (category ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(trimmedCat)
            && !string.Equals(trimmedCat, "Tất cả", StringComparison.OrdinalIgnoreCase)
            && (CategoryKnowledge.ContainsKey(trimmedCat) || CategoryCompetitorDefaults.ContainsKey(trimmedCat)))
        {
            resolvedCategory = CategoryKnowledge.Keys.FirstOrDefault(k => string.Equals(k, trimmedCat, StringComparison.OrdinalIgnoreCase)) ?? trimmedCat;
        }
        else if (matchedRule != null)
        {
            resolvedCategory = matchedRule.InferredCategory;
        }
        else
        {
            resolvedCategory = InferCategoryFromQuery(cleanQuery);
        }

        var competitors = matchedRule?.Competitors
            ?? (CategoryCompetitorDefaults.TryGetValue(resolvedCategory, out var catDef)
                ? catDef.Competitors
                : CategoryCompetitorDefaults["Gia dụng thông minh"].Competitors);

        var compliance = BuildComplianceOps(resolvedCategory);
        var links = BuildSearchLinks(cleanQuery, string.Empty);

        return (resolvedCategory, competitors.ToList(), compliance, links);
    }

    public void EnrichCategorySummary(SourcingCategorySummaryDto cat)
    {
        if (CategoryKnowledge.TryGetValue(cat.Category, out var intel))
        {
            cat.Strengths = intel.Strengths.ToList();
            cat.Weaknesses = intel.Weaknesses.ToList();
            cat.BestChannels = intel.BestChannels;
            cat.RecommendedPlaybook = intel.RecommendedPlaybook;
            return;
        }

        cat.Strengths = new()
        {
            $"Tỷ lệ SKU đạt chuẩn biên ròng >=15% đạt {cat.WinnerRatePct:0.0}%.",
            $"Hệ số giá bình quân đạt x{cat.AvgPriceMultiple:0.00} so với giá vốn về tay."
        };
        cat.Weaknesses = new()
        {
            "Cần đối chiếu cân nặng quy đổi, phí hạ tầng 3.000đ/đơn và tỷ lệ hoàn COD trước khi chốt lô lớn."
        };
        cat.BestChannels = "TikTok Shop Affiliate + Shopee Search";
        cat.RecommendedPlaybook = "Test 10 mẫu qua line nhanh trong 7 ngày, chỉ gom lô khi biên ròng >=15%.";
    }

    public List<SourcingWorkflowTemplateDto> GetWorkflowTemplates() => new()
    {
        new SourcingWorkflowTemplateDto
        {
            Code = "WF-SRC-01",
            Name = "Săn nguồn 1688 Uy tín ➔ Kiểm định Giá vốn ➔ Test 10 mẫu TikTok (7 ngày)",
            TargetGoal = "Loại bỏ hàng rác/bẫy đỏ trước khi xuống tiền ôm hàng, đo CVR thực tế trong 7 ngày với ngân sách tối thiểu.",
            DurationLabel = "7–10 ngày",
            BestForMode = "retail",
            BestForChannel = "tiktok_affiliate",
            KeyKpis = new() { "Biên ròng >= 15%", "Hệ số giá >= 1.95x", "Trust NCC >= 4.7★", "CVR video test >= 2.2%" },
            DefaultSteps = new()
            {
                new() { StepOrder = 1, Title = "Lọc Xưởng Đầu Trâu / Thực lực trên 1688", OwnerRole = "Sourcing", ActionSummary = "Tìm bằng từ khóa CN chuẩn, lọc shop >= 3 năm, Repeat >= 28%." },
                new() { StepOrder = 2, Title = "Tính Landed Cost & Trừ hao COD 15%", OwnerRole = "Tài chính", ActionSummary = "Chia ship nội địa TQ theo lô mẫu, tính cước 26k/kg và phí sàn 2026 (+3.000đ/đơn)." },
                new() { StepOrder = 3, Title = "Đặt 5–10 mẫu test (Line nhanh 5–7 ngày)", OwnerRole = "Vận hành", ActionSummary = "Kiểm ngoại quan, quay sẵn 3 video hook khác nhau ngay khi mở hộp." },
                new() { StepOrder = 4, Title = "Chạy test TikTok Affiliate / Ads nhỏ 7 ngày", OwnerRole = "Content/Ads", ActionSummary = "Đo CTR, CPA và phản hồi bình luận thực tế trước khi đặt lô." },
                new() { StepOrder = 5, Title = "Ra quyết định Scale Lô hay Cắt lỗ", OwnerRole = "Chủ shop", ActionSummary = "Chỉ gom lô >500kg nếu biên ròng >=15% và tỷ lệ hoàn thực tế <=15%." }
            }
        },
        new SourcingWorkflowTemplateDto
        {
            Code = "WF-SRC-02",
            Name = "Vận hành Đơn Đa kênh (TikTok / Shopee) & Chống bom COD 15%",
            TargetGoal = "Giảm tỷ lệ hoàn COD từ 15% xuống dưới 9%, bảo vệ lãi ròng khỏi ship hoàn và chi phí Ads bị đốt.",
            DurationLabel = "Vận hành hàng ngày",
            BestForMode = "retail",
            BestForChannel = "shopee_search",
            KeyKpis = new() { "Tỷ lệ hoàn COD <= 9%", "Xử lý đơn < 4 giờ", "Tỷ lệ đánh giá >= 4.8★", "Bật PiShip miễn 100% ship hoàn" },
            DefaultSteps = new()
            {
                new() { StepOrder = 1, Title = "Xác thực đơn COD giá trị cao & lịch sử hoàn", OwnerRole = "CSKH", ActionSummary = "Gọi/nhắn Zalo xác nhận nhanh đơn lần đầu hoặc đơn >300k trong 2h." },
                new() { StepOrder = 2, Title = "QC ngoại quan + Chèn thiệp hướng dẫn/QR", OwnerRole = "Kho đóng gói", ActionSummary = "Test công năng 100%, dán QR video hướng dẫn dùng để giảm khiếu nại." },
                new() { StepOrder = 3, Title = "Đẩy đơn đồng bộ đa sàn & kích hoạt PiShip", OwnerRole = "Vận hành", ActionSummary = "Phân tuyến SPX/GHN/GHTK nhanh nhất; bật PiShip (2k/đơn) trên Shopee." },
                new() { StepOrder = 4, Title = "Theo dõi đơn giao thất bại lần 1", OwnerRole = "CSKH", ActionSummary = "Nhắc khách nhận lại hoặc chuyển thời gian giao ngay trong ngày." },
                new() { StepOrder = 5, Title = "Đối soát P&L thực nhận & Thu hồi đánh giá 5★", OwnerRole = "Tài chính", ActionSummary = "Khấu trừ phí sàn, 3.000đ hạ tầng, Ads trôi và tự động gửi voucher tái mua." }
            }
        },
        new SourcingWorkflowTemplateDto
        {
            Code = "WF-SRC-03",
            Name = "Ép giá OEM Trắng 1688, Gom cont C/O Form E & Đóng Combo B2B",
            TargetGoal = "Hạ 12–18% giá xuất xưởng và giảm cước từ 26k/kg xuống 15–18k/kg để biến SKU mỏng thành Winner.",
            DurationLabel = "14–21 ngày/lô",
            BestForMode = "bulk",
            BestForChannel = "shopee_search",
            KeyKpis = new() { "Hạ giá xưởng >= 12%", "Cước <= 18.000đ/kg", "AOV Combo >= 150.000đ", "Thuế NK Form E 0%" },
            DefaultSteps = new()
            {
                new() { StepOrder = 1, Title = "Đàm phán WeChat/WangWang bỏ hộp màu lẻ", OwnerRole = "Sourcing", ActionSummary = "Yêu cầu đóng gói bulk/túi OPP giảm thể tích và ép giá theo bậc MOQ >=200." },
                new() { StepOrder = 2, Title = "Đặt in tem/thẻ thương hiệu trắng & Combo 2–24 món", OwnerRole = "Product", ActionSummary = "Đưa AOV vượt ngưỡng 120k–250k để phí hạ tầng 3.000đ/đơn giảm xuống <3%." },
                new() { StepOrder = 3, Title = "Gom hàng kho Bằng Tường / Đông Hưng đi Line Cont", OwnerRole = "Logistics", ActionSummary = "Khai thác C/O Form E chính ngạch (0% thuế NK) hoặc ghép lô >500kg." },
                new() { StepOrder = 4, Title = "Kiểm đếm tại kho VN & Chia bộ sẵn (Pre-kitting)", OwnerRole = "Kho tổng", ActionSummary = "Đóng sẵn 50–100 bộ Combo + dán nhãn phụ NĐ 43 để xuất đơn trong 30 giây." },
                new() { StepOrder = 5, Title = "Chào bán lô B2B & Upsell đơn hàng cũ", OwnerRole = "Sales B2B", ActionSummary = "Chạy báo giá sỉ Zalo/Email cho doanh nghiệp kèm hợp đồng & HĐĐT GTGT." }
            }
        },
        new SourcingWorkflowTemplateDto
        {
            Code = "WF-SRC-04",
            Name = "Sản xuất Video 9:16, Booking KOC Affiliate 15–25% & Scale Kho Fulfillment HN/HCM",
            TargetGoal = "Nhân bản traffic tự nhiên qua dàn KOC Affiliate & rút ngắn thời gian giao hàng xuống 24h tại 2 đầu cầu.",
            DurationLabel = "14 ngày scale",
            BestForMode = "vn_warehouse",
            BestForChannel = "tiktok_affiliate",
            KeyKpis = new() { "20+ KOC nhận mẫu", "Hoa hồng 15–20%", "Giao nội thành < 24h", "ROAS >= 3.2" },
            DefaultSteps = new()
            {
                new() { StepOrder = 1, Title = "Sinh bộ kịch bản 9:16 + Phụ đề SRT (3 góc Hook)", OwnerRole = "Creative", ActionSummary = "Chuẩn bị sẵn Review 30s, Before/After 20s và So sánh bẫy giá rẻ." },
                new() { StepOrder = 2, Title = "Gửi 20 gói mẫu cho KOC ngách phù hợp", OwnerRole = "Affiliate Lead", ActionSummary = "Lọc KOC có tỷ lệ chốt đơn thật, cài hoa hồng mở rộng 15–20%." },
                new() { StepOrder = 3, Title = "Gom bài video win chạy Spark Ads bồi traffic", OwnerRole = "Performance Ads", ActionSummary = "Chỉ đẩy ngân sách vào các video KOC đạt tỷ lệ giữ chân >25% ở giây thứ 3." },
                new() { StepOrder = 4, Title = "Chia tồn kho Fulfillment 2 miền HN & HCM", OwnerRole = "Supply Chain", ActionSummary = "Giảm thời gian giao xuống 1–2 ngày để hạ tỷ lệ hủy đơn ngang." },
                new() { StepOrder = 5, Title = "Tối ưu Livestream khung giờ vàng & Đẩy SKU vào Kho", OwnerRole = "Livestream", ActionSummary = "Ghim deal combo giờ vàng và chốt lịch tái nhập trước khi hết tồn 14 ngày." }
            }
        }
    };

    public WorkflowSimulateResponse SimulateWorkflow(
        WorkflowSimulateRequest req,
        SupplierOffer offer,
        SupplierOfferEvaluatedDto eval,
        SourcingEvalOptions options)
    {
        var templates = GetWorkflowTemplates();
        var template = templates.FirstOrDefault(t => string.Equals(t.Code, req.WorkflowCode?.Trim(), StringComparison.OrdinalIgnoreCase))
                       ?? templates[0];

        var orders = Math.Clamp(req.MonthlyOrders, 10, 50000);
        var salePrice = eval.TargetSalePriceVnd > 0 ? eval.TargetSalePriceVnd : eval.MarketPriceTikTokVn;
        var deliveredOrders = Math.Round(orders * (1m - options.ReturnRatePct / 100m), 0, MidpointRounding.AwayFromZero);
        var monthlyRevenue = Math.Round(deliveredOrders * salePrice, 0, MidpointRounding.AwayFromZero);
        var monthlyNetProfit = Math.Round(orders * eval.NetProfitVnd, 0, MidpointRounding.AwayFromZero);

        var sampleUnits = template.Code == "WF-SRC-03"
            ? Math.Clamp(Math.Max(offer.Moq, 20), 20, 100)
            : (template.Code == "WF-SRC-04" ? Math.Clamp(Math.Max(offer.Moq, 15), 10, 30) : Math.Clamp(Math.Max(offer.Moq, 10), 5, 20));

        var extraPrepCost = template.Code switch
        {
            "WF-SRC-03" => 1200000m,
            "WF-SRC-04" => 1500000m,
            "WF-SRC-02" => 400000m,
            _ => 500000m
        };
        var sampleBudget = Math.Round(eval.ActiveLandedCostVnd * sampleUnits + extraPrepCost, 0, MidpointRounding.AwayFromZero);

        var breakEvenOrders = eval.NetProfitVnd > 0
            ? Math.Max(1, SafeCeilToInt(sampleBudget / int.MaxValue >= eval.NetProfitVnd ? int.MaxValue : sampleBudget / eval.NetProfitVnd))
            : 0;

        var econ = SourcingCalculatorService.GetChannelEconomics(offer.Category, options.Channel);
        var savingIfReducedReturn = Math.Round(
            orders * (Math.Max(0m, options.ReturnRatePct - 8m) / 100m) * (econ.ReturnShipCostVnd + salePrice * econ.AdsPct),
            0,
            MidpointRounding.AwayFromZero);

        var bulkUnitSaving = Math.Max(0m, eval.LandedCostRetailVnd - eval.LandedCostBulkVnd);

        var steps = template.Code switch
        {
            "WF-SRC-02" => new List<WorkflowSimulatedStepDto>
            {
                new() { StepOrder = 1, Title = "Lọc & Xác nhận đơn COD rủi ro", OwnerRole = "CSKH", ActionSummary = $"Xác nhận qua ZNS/Call cho {Math.Ceiling(orders * 0.25m):0} đơn của {offer.SkuCode}.", ComputedMetric = $"Tỷ lệ hoàn đầu vào: {options.ReturnRatePct:0}% (hao {eval.ReturnLossPerOrderVnd:N0}đ/đơn)", StatusTag = options.ReturnRatePct <= 12m ? "Đạt chuẩn" : "Cần siết COD" },
                new() { StepOrder = 2, Title = "Kiểm tra QC & Đóng gói chống sốc", OwnerRole = "Kho", ActionSummary = $"Dán QR hướng dẫn dùng cho '{offer.ProductName}' ({offer.WeightKg:0.##}kg/đơn).", ComputedMetric = $"Ship hoàn: {(econ.ReturnShipCostVnd > 0 ? $"{econ.ReturnShipCostVnd:N0}đ/đơn" : "0đ (đã bật PiShip 2k)")} + Ads trôi", StatusTag = "Đạt chuẩn" },
                new() { StepOrder = 3, Title = "Phân tuyến vận chuyển đa sàn", OwnerRole = "Vận hành", ActionSummary = $"Đẩy {orders:N0} đơn/tháng qua kênh {FormatChannelLabel(options.Channel, eval)}.", ComputedMetric = $"Giao thành công dự kiến: {deliveredOrders:N0} đơn", StatusTag = "Đạt chuẩn" },
                new() { StepOrder = 4, Title = "Kéo giảm hoàn về 8% tiết kiệm ngân sách", OwnerRole = "CSKH", ActionSummary = "Nhắc giao lần 1 + đổi lịch nhận linh hoạt thay vì hoàn hàng ngay.", ComputedMetric = savingIfReducedReturn > 0 ? $"Cứu thêm +{savingIfReducedReturn:N0}đ/tháng" : "Đã ở ngưỡng tối ưu <=8%", StatusTag = savingIfReducedReturn > 0 ? "Cơ hội tăng lãi" : "Đạt chuẩn" },
                new() { StepOrder = 5, Title = "Chốt P&L cuối tháng theo SKU", OwnerRole = "Tài chính", ActionSummary = "Đối soát doanh thu thực nhận, phí sàn, hạ tầng 3.000đ và chi phí Ads.", ComputedMetric = $"Lãi ròng tháng: {monthlyNetProfit:N0}đ ({eval.NetMarginPct:0.0}%)", StatusTag = eval.NetMarginPct >= 15m ? "Đạt chuẩn" : "Cảnh báo" }
            },
            "WF-SRC-03" => new List<WorkflowSimulatedStepDto>
            {
                new() { StepOrder = 1, Title = "Đàm phán ép giá OEM trắng tại xưởng", OwnerRole = "Sourcing", ActionSummary = $"Liên hệ {offer.SupplierName} ({offer.SupplierRegion}) bằng từ khóa '{offer.SearchKeywordCn}'.", ComputedMetric = $"Giá xưởng: {offer.FactoryPriceCny:0.##}¥ | Giảm lô: -{bulkUnitSaving:N0}đ/sp", StatusTag = bulkUnitSaving > 0 ? "Tiết kiệm lớn" : "Giữ nguyên" },
                new() { StepOrder = 2, Title = "Đóng gói Combo / In tem thương hiệu", OwnerRole = "Product", ActionSummary = string.IsNullOrWhiteSpace(offer.ComboIdea) ? "Ghép bộ 2–3 phụ kiện nâng AOV." : offer.ComboIdea, ComputedMetric = $"Giá vốn lô dự kiến: {eval.LandedCostBulkVnd:N0}đ/sp", StatusTag = "Đạt chuẩn" },
                new() { StepOrder = 3, Title = "Gom hàng ghép cont C/O Form E", OwnerRole = "Logistics", ActionSummary = $"Tính trọng lượng lô {sampleUnits}–{orders} sp ({offer.WeightKg * orders:0.#}kg/tháng).", ComputedMetric = $"Vốn đặt lô khởi điểm ({sampleUnits} sp): {sampleBudget:N0}đ", StatusTag = "Đạt chuẩn" },
                new() { StepOrder = 4, Title = "Khai thác chiến lược giảm giá vốn", OwnerRole = "Supply Chain", ActionSummary = string.IsNullOrWhiteSpace(offer.CostDownStrategy) ? "Bỏ hộp cồng kềnh, đi line chính ngạch." : offer.CostDownStrategy, ComputedMetric = $"Hệ số giá: x{eval.PriceMultiple:0.00} | Hòa vốn: {(breakEvenOrders > 0 ? $"{breakEvenOrders} đơn" : "Không khả thi")}", StatusTag = eval.PriceMultiple >= 1.95m ? "Đạt chuẩn" : "Cần tối ưu" },
                new() { StepOrder = 5, Title = "Dự phóng P&L quy mô lô hàng tháng", OwnerRole = "Tài chính", ActionSummary = $"Bán {orders:N0} đơn/tháng ở mức giá mục tiêu {salePrice:N0}đ.", ComputedMetric = $"Doanh thu: {monthlyRevenue:N0}đ | Lãi ròng: {monthlyNetProfit:N0}đ", StatusTag = monthlyNetProfit > 0 && eval.NetMarginPct >= 15m ? "Đạt chuẩn" : "Cảnh báo" }
            },
            "WF-SRC-04" => new List<WorkflowSimulatedStepDto>
            {
                new() { StepOrder = 1, Title = "Sản xuất kịch bản Video 9:16 + Phụ đề SRT", OwnerRole = "Creative", ActionSummary = $"Dựng 3 video review & trước-sau cho '{offer.ProductName}'.", ComputedMetric = $"Giá bán mục tiêu: {salePrice:N0}đ (chênh sàn {eval.MarketGapVnd:N0}đ)", StatusTag = "Đạt chuẩn" },
                new() { StepOrder = 2, Title = "Booking 15–20 KOC Affiliate", OwnerRole = "Affiliate", ActionSummary = $"Gửi {sampleUnits} mẫu thử tới KOC ngành '{offer.Category}'.", ComputedMetric = $"Ngân sách mẫu + seeding: {sampleBudget:N0}đ", StatusTag = "Đạt chuẩn" },
                new() { StepOrder = 3, Title = "Chạy Spark Ads khuếch đại video win", OwnerRole = "Ads", ActionSummary = "Bơm ngân sách vào các clip có tỷ lệ xem 3 giây đầu cao nhất.", ComputedMetric = $"Biên ròng đơn vị: {eval.NetMarginPct:0.0}% ({eval.NetProfitVnd:N0}đ/đơn)", StatusTag = eval.NetMarginPct >= 15m ? "Đạt chuẩn" : "Cần tăng giá/combo" },
                new() { StepOrder = 4, Title = "Đẩy tồn kho Fulfillment HN & HCM", OwnerRole = "Logistics", ActionSummary = "Rút ngắn giao hàng còn 24–48h để hạ hoàn ngang.", ComputedMetric = $"Số đơn hòa vốn chi phí seeding: {(breakEvenOrders > 0 ? $"{breakEvenOrders} đơn" : "Không đạt")}", StatusTag = breakEvenOrders > 0 && breakEvenOrders <= orders ? "Đạt chuẩn" : "Cảnh báo" },
                new() { StepOrder = 5, Title = "Tổng kết quy mô tháng", OwnerRole = "Chủ shop", ActionSummary = $"Chốt doanh số {orders:N0} đơn/tháng ({deliveredOrders:N0} đơn giao thành công).", ComputedMetric = $"Doanh thu: {monthlyRevenue:N0}đ | Lãi ròng: {monthlyNetProfit:N0}đ", StatusTag = eval.Verdict == "NÊN LÀM" ? "Đạt chuẩn" : "Cần kiểm soát" }
            },
            _ => new List<WorkflowSimulatedStepDto>
            {
                new() { StepOrder = 1, Title = "Kiểm định hồ sơ nhà cung cấp", OwnerRole = "Sourcing", ActionSummary = $"Xác minh {offer.SupplierName} ({offer.BadgeTier}, {offer.TrustScore:0.0}★, {offer.YearsInBusiness} năm).", ComputedMetric = $"Tỷ lệ mua lại: {offer.RepeatBuyerRatePct:0}% | Lô mẫu: {eval.SampleOrderQtyUsed} sp", StatusTag = offer.TrustScore >= 4.6m ? "Đạt chuẩn" : "Kiểm kỹ" },
                new() { StepOrder = 2, Title = "Tính Landed Cost & Trừ hao rủi ro", OwnerRole = "Tài chính", ActionSummary = $"Tỷ giá {options.CnyRate:N0}đ/CNY, chế độ {options.Mode}, hoàn COD {options.ReturnRatePct:0}%.", ComputedMetric = $"Giá vốn: {eval.ActiveLandedCostVnd:N0}đ | Lỗ hoàn/đơn: {eval.ReturnLossPerOrderVnd:N0}đ", StatusTag = eval.IsRedOceanTrap ? "Cảnh báo bẫy đỏ" : "Đạt chuẩn" },
                new() { StepOrder = 3, Title = "Nhập lô test mẫu 7 ngày", OwnerRole = "Vận hành", ActionSummary = $"Đặt {sampleUnits} mẫu để kiểm tra chất lượng thực tế và quay video test.", ComputedMetric = $"Ngân sách test + quay dựng: {sampleBudget:N0}đ", StatusTag = "Đạt chuẩn" },
                new() { StepOrder = 4, Title = "Đo điểm hòa vốn trước khi Scale", OwnerRole = "Performance", ActionSummary = $"Chạy test trên kênh {FormatChannelLabel(options.Channel, eval)} ở giá {salePrice:N0}đ.", ComputedMetric = breakEvenOrders > 0 ? $"Hòa vốn mẫu sau {breakEvenOrders} đơn ({eval.NetProfitVnd:N0}đ/đơn)" : "Lãi đơn vị <= 0 (Không hòa vốn)", StatusTag = breakEvenOrders > 0 && breakEvenOrders <= 40 ? "Đạt chuẩn" : "Cảnh báo" },
                new() { StepOrder = 5, Title = "Dự phóng quy mô 30 ngày", OwnerRole = "Chủ shop", ActionSummary = $"Giả lập {orders:N0} đơn/tháng ({deliveredOrders:N0} đơn thành công sau hoàn).", ComputedMetric = $"Doanh thu: {monthlyRevenue:N0}đ | Lãi ròng: {monthlyNetProfit:N0}đ ({eval.NetMarginPct:0.0}%)", StatusTag = eval.Verdict == "NÊN LÀM" ? "Đạt chuẩn" : (eval.Verdict == "LOẠI" ? "Cảnh báo" : "Cần tối ưu") }
            }
        };

        var recommendedAction = eval.IsRedOceanTrap || eval.NetProfitVnd <= 0
            ? $"KHÔNG khuyến nghị chạy đơn lẻ SKU {offer.SkuCode} ở chế độ {options.Mode} (lãi ròng {eval.NetProfitVnd:N0}đ/đơn). Hãy chuyển sang kịch bản SC-COMBO hoặc B2B."
            : (eval.Verdict == "NÊN LÀM"
                ? $"Khuyến nghị TRIỂN KHAI NGAY theo {template.Code}: dự toán {sampleBudget:N0}đ cho {sampleUnits} mẫu, hòa vốn sau {breakEvenOrders} đơn; quy mô {orders:N0} đơn/tháng cho lãi ròng {monthlyNetProfit:N0}đ."
                : $"CẦN TỐI ƯU trước khi scale mạnh: hiện biên đạt {eval.NetMarginPct:0.0}%. Chuyển chế độ Lô >500kg (giá vốn {eval.LandedCostBulkVnd:N0}đ) hoặc đóng Combo theo gợi ý.");

        return new WorkflowSimulateResponse
        {
            WorkflowCode = template.Code,
            WorkflowName = template.Name,
            SkuCode = offer.SkuCode,
            ProductName = offer.ProductName,
            Category = offer.Category,
            MonthlyOrders = orders,
            Verdict = eval.Verdict,
            EstimatedSampleBudgetVnd = sampleBudget,
            MonthlyRevenueVnd = monthlyRevenue,
            MonthlyNetProfitVnd = monthlyNetProfit,
            BreakEvenOrders = breakEvenOrders,
            RecommendedAction = recommendedAction,
            OptionsUsed = options,
            Steps = steps
        };
    }

    private static MultiAngleAnalysisDto BuildMultiAngleAnalysis(
        SupplierOffer offer,
        SupplierOfferEvaluatedDto dto,
        SourcingEvalOptions opt)
    {
        var salePrice = offer.TargetSalePriceVnd > 0
            ? offer.TargetSalePriceVnd
            : (offer.MarketPriceTikTokVn > 0 ? offer.MarketPriceTikTokVn : 1m);

        var matchedRule = FindKeywordRule($"{offer.ProductName} {offer.SubNiche} {offer.SkuCode}");
        var catDef = CategoryCompetitorDefaults.TryGetValue(offer.Category, out var d)
            ? d
            : CategoryCompetitorDefaults["Gia dụng thông minh"];

        var competitors = (matchedRule?.Competitors ?? catDef.Competitors).ToList();
        var painPoints = (matchedRule?.PainPoints ?? catDef.PainPoints).ToList();
        var scenarios = BuildScenarios(offer, dto, opt, salePrice);
        var comboScenario = scenarios.First(s => s.ScenarioCode == "SC-COMBO");

        var packSizeWarning = salePrice < 35000m
            ? $"CẢNH BÁO ĐƠN GIÁ THẤP ({salePrice:N0}đ < 35.000đ): Chỉ riêng phí hạ tầng 3.000đ/đơn đã chiếm {(3000m / Math.Max(1m, salePrice) * 100m):0.0}% doanh thu (+ 2.000đ đóng gói + {dto.PlatformFeePctApplied:0.#}% phí sàn). Bán lẻ 1 cái chắc chắn LỖ; hãy đóng Combo {comboScenario.PackSize} cái ({comboScenario.SalePriceVnd:N0}đ) để kéo phí hạ tầng xuống còn {(3000m / Math.Max(1m, comboScenario.SalePriceVnd) * 100m):0.0}%."
            : string.Empty;

        var compliance = BuildComplianceOps(offer.Category);
        var links = BuildSearchLinks(offer.ProductName, offer.SearchKeywordCn);
        var (bull, bear, goCriteria, stopLoss) = BuildBullBearAndDecisionGates(offer, dto, opt, scenarios, compliance);

        return new MultiAngleAnalysisDto
        {
            Competitors = competitors,
            Scenarios = scenarios,
            BuyerPainPoints = painPoints,
            BullCase = bull,
            BearCase = bear,
            GoCriteria = goCriteria,
            StopLossCriteria = stopLoss,
            ComplianceOps = compliance,
            LiveSearchLinks = links,
            PackSizeWarning = packSizeWarning
        };
    }

    private static List<EconomicsScenarioDto> BuildScenarios(
        SupplierOffer offer,
        SupplierOfferEvaluatedDto dto,
        SourcingEvalOptions opt,
        decimal salePrice)
    {
        var currentEcon = SourcingCalculatorService.GetChannelEconomics(offer.Category, opt.Channel);
        var (retPlatAds, retLoss, retNet, retMargin) = SourcingCalculatorService.ComputeOrderEconomics(
            dto.ActiveLandedCostVnd, salePrice, currentEcon, opt.ReturnRatePct);

        // SC-COMBO: Auto pack size to defeat the 3,000đ fixed order fee
        var comboPack = salePrice switch
        {
            < 10000m => 24,
            < 25000m => 12,
            < 80000m => 3,
            < 200000m => 2,
            _ => 1
        };

        decimal comboUnitLanded;
        decimal comboOrderLanded;
        decimal comboSalePrice;
        string comboTitle;
        string comboInsight;

        if (comboPack > 1)
        {
            comboUnitLanded = dto.LandedCostBulkVnd;
            comboOrderLanded = Math.Round(comboUnitLanded * comboPack, 0, MidpointRounding.AwayFromZero);
            var rawComboSale = Math.Round(salePrice * comboPack * 0.95m, 0, MidpointRounding.AwayFromZero);
            comboSalePrice = salePrice < 10000m ? Math.Max(129000m, rawComboSale) : rawComboSale;
            comboTitle = $"Đóng Combo / Hộp {comboPack} cái (AOV {comboSalePrice:N0}đ)";
            comboInsight = $"Phí hạ tầng 3.000đ giảm từ {(3000m / Math.Max(1m, salePrice) * 100m):0.0}% xuống chỉ còn {(3000m / Math.Max(1m, comboSalePrice) * 100m):0.0}% doanh thu.";
        }
        else
        {
            comboUnitLanded = Math.Round(dto.LandedCostBulkVnd * 1.18m, 0, MidpointRounding.AwayFromZero);
            comboOrderLanded = comboUnitLanded;
            comboSalePrice = Math.Round(salePrice * 1.35m, 0, MidpointRounding.AwayFromZero);
            comboTitle = $"Combo 1 SP + Phụ kiện giải lỗi 1★ (1.35x AOV)";
            comboInsight = $"Ghép phụ kiện đi kèm (COGS +18%) giúp tăng AOV lên {comboSalePrice:N0}đ (+35%) và giảm tỷ lệ trả hàng.";
        }

        var comboChannel = opt.Channel == "ads_landing" ? "tiktok_affiliate" : opt.Channel;
        var comboEcon = SourcingCalculatorService.GetChannelEconomics(offer.Category, comboChannel);
        var comboReturnRate = Math.Max(4m, opt.ReturnRatePct - 3m);
        var (comboPlatAds, comboRetLoss, comboNet, comboMargin) = SourcingCalculatorService.ComputeOrderEconomics(
            comboOrderLanded, comboSalePrice, comboEcon, comboReturnRate);

        // SC-BULK-FORME: >500kg + C/O Form E (0% import tariff) on Shopee Search (w/ PiShip)
        var bulkFormELanded = Math.Round(dto.LandedCostBulkVnd * 0.96m, 0, MidpointRounding.AwayFromZero);
        var shopeeEcon = SourcingCalculatorService.GetChannelEconomics(offer.Category, "shopee_search");
        var formEReturnRate = Math.Max(4m, opt.ReturnRatePct - 2m);
        var (formEPlatAds, formERetLoss, formENet, formEMargin) = SourcingCalculatorService.ComputeOrderEconomics(
            bulkFormELanded, salePrice, shopeeEcon, formEReturnRate);

        // SC-B2B: Wholesale / Corporate Contract (MOQ 50–200, 0% platform fee, 0% COD return, -18% discount, VAT invoice)
        var b2bQty = Math.Clamp(Math.Max(offer.Moq, 50), 50, 200);
        var b2bUnitPrice = Math.Round(salePrice * 0.82m, 0, MidpointRounding.AwayFromZero);
        var b2bOrderRevenue = b2bUnitPrice * b2bQty;
        var b2bOrderCogs = dto.LandedCostBulkVnd * b2bQty;
        var b2bOpsCost = Math.Round(b2bOrderRevenue * 0.025m + b2bQty * 1000m, 0, MidpointRounding.AwayFromZero);
        var b2bNetProfit = b2bOrderRevenue - b2bOrderCogs - b2bOpsCost;
        var b2bMargin = b2bOrderRevenue > 0
            ? Math.Round((b2bNetProfit / b2bOrderRevenue) * 100m, 1, MidpointRounding.AwayFromZero)
            : 0m;

        return new List<EconomicsScenarioDto>
        {
            new()
            {
                ScenarioCode = "SC-RETAIL",
                Title = "Bán lẻ 1 đơn vị (Kênh & chế độ hiện tại)",
                PackSize = 1,
                UnitLandedCostVnd = dto.ActiveLandedCostVnd,
                SalePriceVnd = salePrice,
                PlatformAndAdsCostVnd = retPlatAds,
                ReturnLossVnd = retLoss,
                NetProfitPerOrderVnd = retNet,
                NetMarginPct = retMargin,
                Verdict = ScenarioVerdict(retNet, retMargin),
                KeyInsight = salePrice < 35000m
                    ? $"Bị phí hạ tầng 3.000đ + đóng gói 2.000đ bào mòn nặng; lỗ {retNet:N0}đ/đơn."
                    : $"Lãi ròng {retNet:N0}đ/đơn ({retMargin:0.0}%) ở giá vốn {dto.ActiveLandedCostVnd:N0}đ."
            },
            new()
            {
                ScenarioCode = "SC-COMBO",
                Title = comboTitle,
                PackSize = comboPack,
                UnitLandedCostVnd = comboUnitLanded,
                SalePriceVnd = comboSalePrice,
                PlatformAndAdsCostVnd = comboPlatAds,
                ReturnLossVnd = comboRetLoss,
                NetProfitPerOrderVnd = comboNet,
                NetMarginPct = comboMargin,
                Verdict = ScenarioVerdict(comboNet, comboMargin),
                KeyInsight = comboInsight
            },
            new()
            {
                ScenarioCode = "SC-BULK-FORME",
                Title = "Nhập lô >500kg + C/O Form E (0% thuế NK · Shopee Search)",
                PackSize = 1,
                UnitLandedCostVnd = bulkFormELanded,
                SalePriceVnd = salePrice,
                PlatformAndAdsCostVnd = formEPlatAds,
                ReturnLossVnd = formERetLoss,
                NetProfitPerOrderVnd = formENet,
                NetMarginPct = formEMargin,
                Verdict = ScenarioVerdict(formENet, formEMargin),
                KeyInsight = $"Thuế NK 0% (Form E) + cước 18k/kg kéo giá vốn về {bulkFormELanded:N0}đ; bật PiShip miễn 100% ship hoàn."
            },
            new()
            {
                ScenarioCode = "SC-B2B",
                Title = $"Hợp đồng B2B / Sỉ đại lý ({b2bQty} sp · 0% sàn · HĐĐT VAT)",
                PackSize = b2bQty,
                UnitLandedCostVnd = dto.LandedCostBulkVnd,
                SalePriceVnd = b2bOrderRevenue,
                PlatformAndAdsCostVnd = b2bOpsCost,
                ReturnLossVnd = 0m,
                NetProfitPerOrderVnd = b2bNetProfit,
                NetMarginPct = b2bMargin,
                Verdict = ScenarioVerdict(b2bNetProfit, b2bMargin),
                KeyInsight = $"Chiết khấu 18% còn {b2bUnitPrice:N0}đ/sp, cọc 50% trước (0% bom COD, 0% phí sàn) -> lãi hợp đồng {b2bNetProfit:N0}đ."
            }
        };
    }

    private static (List<string> Bull, List<string> Bear, string GoCriteria, string StopLoss) BuildBullBearAndDecisionGates(
        SupplierOffer offer,
        SupplierOfferEvaluatedDto dto,
        SourcingEvalOptions opt,
        List<EconomicsScenarioDto> scenarios,
        ComplianceOpsPerspectiveDto compliance)
    {
        var combo = scenarios.First(s => s.ScenarioCode == "SC-COMBO");
        var b2b = scenarios.First(s => s.ScenarioCode == "SC-B2B");

        var bull = new List<string>
        {
            $"Giá vốn lô >500kg kéo về {dto.LandedCostBulkVnd:N0}đ/sp (giảm {Math.Max(0m, dto.LandedCostRetailVnd - dto.LandedCostBulkVnd):N0}đ so với nhập lẻ), giúp kịch bản Combo đạt biên {combo.NetMarginPct:0.0}% ({combo.NetProfitPerOrderVnd:N0}đ/đơn).",
            $"Xưởng {offer.BadgeTier} ({offer.TrustScore:0.0}★, {offer.YearsInBusiness} năm, Repeat {offer.RepeatBuyerRatePct:0}%) giảm rủi ro giao sai quy cách khi đặt lại lô 2.",
            !string.IsNullOrWhiteSpace(offer.ComboIdea)
                ? $"Dư địa tăng AOV rõ rệt: {offer.ComboIdea}"
                : $"Kênh B2B/Sỉ ({b2b.PackSize} sp, chiết khấu 18%) mang lại lãi gộp hợp đồng {b2b.NetProfitPerOrderVnd:N0}đ với 0% rủi ro bom COD.",
            $"Khai thác chính ngạch C/O Form E (0% thuế NK) giúp hợp thức hóa đầu vào xuất HĐĐT VAT ({compliance.ImportDutyMfnVsFormE})."
        };

        var bear = new List<string>
        {
            offer.IsRedOceanTrap || dto.NetMarginPct < 15m
                ? $"Bán lẻ 1 đơn vị hiện chỉ đạt biên {dto.NetMarginPct:0.0}% ({dto.NetProfitVnd:N0}đ/đơn) do phí sàn {dto.PlatformFeePctApplied:0.#}% + {dto.FixedOrderFeeVnd:N0}đ/đơn + tổng kho phá giá."
                : $"Biên thực nhận phụ thuộc mạnh vào kiểm soát hoàn COD (mức ngành {compliance.TypicalCodReturnBand}); nếu hoàn vượt 20% lãi ròng sụt nhanh.",
            $"Phí sàn 2025–2026 trên Shopee & TikTok Shop có thể chạm 22%–35% GMV nếu bật thêm Voucher Xtra (5–5.5%) và KOC Affiliate (15–20%).",
            $"Rủi ro tuân thủ & khóa listing: {compliance.SpecializedInspection}",
            offer.WeightKg >= 0.5m
                ? $"Trọng lượng {offer.WeightKg:0.##}kg dễ bị tính cân nặng quy đổi (D×R×C/6000) khi vận chuyển TQ→VN và phát sinh phụ phí cồng kềnh."
                : $"Thời gian hàng về từ TQ mất 5–10 ngày (HCM chậm hơn HN 2–4 ngày); đứt hàng giữa chiến dịch KOC sẽ làm tụt điểm hiển thị."
        };

        var minRoas = opt.Channel == "shopee_search" ? "ROAS Shopee >= 3.5" : (opt.Channel == "ads_landing" ? "ROAS Ads >= 3.8" : "TikTok GMV Max ROAS >= 2.8");
        var goCriteria = $"GO (Scale lô >500kg / Form E) khi: Test {dto.SampleOrderQtyUsed}–30 mẫu đạt CVR >= 2.2%, {minRoas}, tỷ lệ hoàn COD thực tế <= 12%, đánh giá >= 4.7★ và biên ròng sau Ads >= 15% (ưu tiên đóng Combo {combo.PackSize} sp nếu AOV lẻ < 80k).";
        var stopLoss = $"STOP-LOSS (Cắt lỗ / Bỏ SKU) khi: Sau 7 ngày hoặc chi 1.500.000đ Ads test mà CPA > 35% giá bán, tỷ lệ hoàn COD > 18%, phát sinh lỗi kỹ thuật/hợp quy hàng loạt (>3% đơn lỗi), hoặc đối thủ Mall hạ giá sàn thấp hơn giá vốn lô x1.5.";

        return (bull, bear, goCriteria, stopLoss);
    }

    private static ComplianceOpsPerspectiveDto BuildComplianceOps(string category)
    {
        var profile = ComplianceProfiles.TryGetValue(category, out var p)
            ? p
            : ComplianceProfiles["Gia dụng thông minh"];

        var shopee = SourcingCalculatorService.GetChannelEconomics(category, "shopee_search");
        var tiktok = SourcingCalculatorService.GetChannelEconomics(category, "tiktok_affiliate");

        return new ComplianceOpsPerspectiveDto
        {
            HsCodeHint = profile.HsCodeHint,
            ImportDutyMfnVsFormE = profile.ImportDutyMfnVsFormE,
            SpecializedInspection = profile.SpecializedInspection,
            ShopeeFee2026 = $"Cố định {shopee.CommissionPct * 100m:0.#}% + Xử lý GD 6% + Hạ tầng 3.000đ + PiShip 2.000đ (miễn 100% ship hoàn; tùy chọn Voucher Xtra +5–5.5%)",
            TikTokFee2026 = $"Hoa hồng {tiktok.CommissionPct * 100m:0.#}% + Giao dịch 6% (từ 09/05/2026) + Xử lý đơn 3.000đ (Non-Mall chịu 100% ship hoàn ~18k)",
            LazadaFee2026 = "Shop Thường: Cố định 3%–4.4% (0% 90 ngày đầu) + ~8.9%–10% thanh toán/xử lý (hoặc 18–27% nếu bật Freeship Max)",
            TypicalCodReturnBand = profile.TypicalCodReturnBand,
            PackagingAndWarrantyNote = profile.PackagingAndWarrantyNote
        };
    }

    private static List<ExternalSearchLinkDto> BuildSearchLinks(string productName, string searchKeywordCn)
    {
        var cleanVi = ExtractCoreKeywords(productName);
        var encodedVi = Uri.EscapeDataString(cleanVi);
        var cnQuery = string.IsNullOrWhiteSpace(searchKeywordCn) ? cleanVi : searchKeywordCn.Trim();
        var encodedCn = Uri.EscapeDataString(cnQuery);

        return new List<ExternalSearchLinkDto>
        {
            new() { Platform = "Shopee VN", Label = $"Tìm '{cleanVi}' trên Shopee", Url = $"https://shopee.vn/search?keyword={encodedVi}", Purpose = "So giá sàn thực tế, lượt bán/tháng & lọc shop Mall" },
            new() { Platform = "TikTok Shop VN", Label = $"Tìm '{cleanVi}' trên TikTok", Url = $"https://www.tiktok.com/search?q={encodedVi}", Purpose = "Xem video viral, hook 3s đầu & mức hoa hồng KOC" },
            new() { Platform = "Lazada VN", Label = $"Tìm '{cleanVi}' trên Lazada", Url = $"https://www.lazada.vn/catalog/?q={encodedVi}", Purpose = "Kiểm tra mặt bằng giá LazMall & đối thủ đa kênh" },
            new() { Platform = "Tiki VN", Label = $"Tìm '{cleanVi}' trên Tiki", Url = $"https://tiki.vn/search?q={encodedVi}", Purpose = "Đối chiếu giá bán chính hãng Tiki Trading (giao 2h)" },
            new() { Platform = "Google Shopping VN", Label = "Google Shopping VN", Url = $"https://www.google.com/search?tbm=shop&q={encodedVi}", Purpose = "So giá website ngoài sàn & nhà phân phối chính hãng" },
            new() { Platform = "1688 CN", Label = $"Tìm xưởng 1688 ({cnQuery})", Url = $"https://s.1688.com/selloffer/offer_search.htm?keywords={encodedCn}", Purpose = "Tra giá xuất xưởng gốc, MOQ & shop Đầu Trâu" },
            new() { Platform = "Taobao CN", Label = $"Test mẫu Taobao ({cnQuery})", Url = $"https://s.taobao.com/search?q={encodedCn}", Purpose = "Mua 1–3 mẫu test nhanh & đọc đánh giá thật nội địa TQ" },
            new() { Platform = "Metric / Kalodata", Label = "Báo cáo Metric / Kalodata", Url = $"https://www.google.com/search?q=site%3Ametric.vn+OR+site%3Akalodata.com+{encodedVi}", Purpose = "Tra quy mô doanh thu ngành hàng & top shop dẫn đầu" }
        };
    }

    private static List<string> DetermineBestPlatforms(SupplierOffer offer, SupplierOfferEvaluatedDto dto)
    {
        var list = new List<string>();
        if (dto.PriceMultiple >= 2.2m || offer.Category.Contains("Công nghệ") || offer.Category.Contains("Gia dụng") || offer.Category.Contains("Livestream") || offer.Category.Contains("Decor"))
        {
            list.Add("TikTok Shop Video/Live");
        }
        if (!offer.IsRedOceanTrap)
        {
            list.Add("Shopee Search");
        }
        if (dto.NetMarginPct >= 18m && dto.PriceMultiple >= 2.35m)
        {
            list.Add("Landing Page Ads");
        }
        if (offer.Category.Contains("B2B") || offer.Category.Contains("văn phòng", StringComparison.OrdinalIgnoreCase))
        {
            list.Add("B2B Doanh nghiệp");
        }
        if (list.Count == 0)
        {
            list.Add("Shopee Combo / B2B Lô");
        }
        return list.Distinct().ToList();
    }

    private static List<PlatformBenchmarkDto> BuildPlatformBenchmarks(
        SupplierOffer offer,
        SupplierOfferEvaluatedDto dto,
        SourcingEvalOptions opt)
    {
        var base1688 = offer.FactoryPriceCny > 0
            ? Math.Round(offer.FactoryPriceCny * opt.CnyRate, 0, MidpointRounding.AwayFromZero)
            : Math.Round(dto.LandedCostBulkVnd * 0.72m, 0, MidpointRounding.AwayFromZero);

        var taobaoEst = Math.Round(base1688 * 1.28m + Math.Min(12000m, base1688 * 0.35m), 0, MidpointRounding.AwayFromZero);
        var tiktokRetail = offer.MarketPriceTikTokVn > 0 ? offer.MarketPriceTikTokVn : dto.TargetSalePriceVnd;
        var shopeeEst = Math.Round(tiktokRetail * 0.95m, 0, MidpointRounding.AwayFromZero);
        var lazadaEst = Math.Round(tiktokRetail * 1.02m, 0, MidpointRounding.AwayFromZero);
        var vnWholesaleEst = offer.LocalWholesaleVnd > 0
            ? offer.LocalWholesaleVnd
            : Math.Min(
                Math.Round(dto.LandedCostBulkVnd * 1.24m, 0, MidpointRounding.AwayFromZero),
                Math.Max(dto.LandedCostBulkVnd + 500m, Math.Round(tiktokRetail * 0.78m, 0, MidpointRounding.AwayFromZero)));

        var tiktokEcon = SourcingCalculatorService.GetChannelEconomics(offer.Category, "tiktok_affiliate");
        var shopeeEcon = SourcingCalculatorService.GetChannelEconomics(offer.Category, "shopee_search");

        return new List<PlatformBenchmarkDto>
        {
            new()
            {
                PlatformName = "1688 (Xưởng gốc)",
                RoleLabel = "Nguồn nhập sỉ gốc",
                EstimatedPriceVnd = base1688,
                LeadTimeLabel = "5–10 ngày về kho VN",
                TrustLevel = $"{offer.BadgeTier} ({offer.TrustScore:0.0}★)",
                Note = $"MOQ {offer.Moq} · Ship nội địa {offer.DomesticCnShipCny:0.##}¥/đơn (chia {dto.SampleOrderQtyUsed} mẫu) · Về tay lẻ {dto.LandedCostRetailVnd:N0}đ / Lô {dto.LandedCostBulkVnd:N0}đ."
            },
            new()
            {
                PlatformName = "Taobao / Douyin (Bắt trend sớm)",
                RoleLabel = "Test mẫu lẻ & Bắt trend",
                EstimatedPriceVnd = taobaoEst,
                LeadTimeLabel = "4–7 ngày line nhanh",
                TrustLevel = "Kiểm định qua đánh giá thật",
                Note = "Đặt 1–3 mẫu test chất lượng & lấy video tham khảo trước khi sang 1688 đặt lô sỉ."
            },
            new()
            {
                PlatformName = "TikTok Shop VN (Bán lẻ & Affiliate)",
                RoleLabel = "Kênh xả hàng & Viral Video",
                EstimatedPriceVnd = tiktokRetail,
                LeadTimeLabel = "Giao 1–3 ngày nội địa",
                TrustLevel = dto.PriceMultiple >= 1.95m ? "Dư địa Affiliate tốt" : "Biên mỏng cần combo",
                Note = $"Phí 2026: {tiktokEcon.CommissionPct * 100m:0.#}% HH + 6% GD + 3.000đ/đơn. Giá sàn {tiktokRetail:N0}đ · Mục tiêu {dto.TargetSalePriceVnd:N0}đ."
            },
            new()
            {
                PlatformName = "Shopee VN (Tìm kiếm nhu cầu)",
                RoleLabel = "Đo giá sàn & Traffic tự nhiên",
                EstimatedPriceVnd = shopeeEst,
                LeadTimeLabel = "Giao 1–4 ngày nội địa",
                TrustLevel = offer.IsRedOceanTrap ? "Cạnh tranh giá khốc liệt" : "Ổn định tìm kiếm chủ động",
                Note = $"Phí 2026: {shopeeEcon.CommissionPct * 100m:0.#}% cố định + 6% TT + 3.000đ hạ tầng + 2.000đ PiShip (miễn 100% ship hoàn)."
            },
            new()
            {
                PlatformName = "Lazada VN / Tiki (Sàn đa kênh)",
                RoleLabel = "Kênh Mall & Hàng chính hãng",
                EstimatedPriceVnd = lazadaEst,
                LeadTimeLabel = "Giao 1–3 ngày (TikiNow 2h)",
                TrustLevel = "Tiki kiểm soát thương hiệu chặt",
                Note = "Lazada Shop Thường: cố định 3%–4.4% (0% 90 ngày đầu) + ~9% thanh toán/xử lý đơn; hoàn trả phí cố định nếu hủy/hoàn."
            },
            new()
            {
                PlatformName = "Tổng kho VN (Đồng Xuân / Kim Biên / Chợ Sỉ)",
                RoleLabel = "Đệm tồn kho & Chống đứt hàng",
                EstimatedPriceVnd = vnWholesaleEst,
                LeadTimeLabel = "Giao ngay 24–48 giờ",
                TrustLevel = offer.LocalWholesaleVnd > 0 ? "Có sẵn kho sỉ VN" : "Ước tính nhập sỉ nội địa",
                Note = "Dùng khi đơn tăng đột biến chờ hàng cont TQ về, có thể kiểm mẫu trực tiếp tại kho HN/HCM."
            }
        };
    }

    private static KeywordRule? FindKeywordRule(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        foreach (var rule in KeywordRules)
        {
            if (rule.Keywords.Any(k => text.Contains(k, StringComparison.OrdinalIgnoreCase)))
            {
                return rule;
            }
        }
        return null;
    }

    private static string InferCategoryFromQuery(string query)
    {
        var q = query.ToLowerInvariant();
        if (q.Contains("ô tô") || q.Contains("xe máy") || q.Contains("xe hơi")) return "Phụ kiện Ô tô & Du lịch";
        if (q.Contains("bỉm") || q.Contains("bé") || q.Contains("sữa")) return "Mẹ & Bé";
        if (q.Contains("mèo") || q.Contains("chó") || q.Contains("pet")) return "Thú cưng & Học tập";
        if (q.Contains("kính") || q.Contains("ví") || q.Contains("đồng hồ") || q.Contains("tất")) return "Thời trang & Phụ kiện (Không size)";
        if (q.Contains("quà tặng") || q.Contains("logo") || q.Contains("b2b")) return "Quà tặng Doanh nghiệp B2B";
        if (q.Contains("bút") || q.Contains("sổ") || q.Contains("văn phòng")) return "Vật dụng văn phòng";
        if (q.Contains("đèn") || q.Contains("led") || q.Contains("decor") || q.Contains("ghế")) return "Smart Home & Decor";
        if (q.Contains("sạc") || q.Contains("pin") || q.Contains("quạt") || q.Contains("cáp")) return "Công nghệ & Desk Setup";
        return "Gia dụng thông minh";
    }

    private static string ExtractCoreKeywords(string raw)
    {
        var cleaned = raw.Split('(')[0].Split('+')[0].Trim();
        var words = cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(6);
        var result = string.Join(' ', words);
        return string.IsNullOrWhiteSpace(result) ? raw.Trim() : result;
    }

    private static string ScenarioVerdict(decimal netProfit, decimal netMarginPct)
    {
        if (netProfit <= 0m) return "LOẠI";
        if (netMarginPct >= 15m) return "NÊN LÀM";
        return "COMBO / GOM LÔ";
    }

    private static string FormatChannelLabel(string channel, SupplierOfferEvaluatedDto eval) => channel switch
    {
        "ads_landing" => "Landing Page Ads (Phí 2% + Ads 26% + 3PL 26k)",
        "shopee_search" => $"Shopee Search (Phí {eval.PlatformFeePctApplied:0.#}% + 3k hạ tầng + 2k PiShip + 12% Ads/Voucher)",
        _ => $"TikTok Affiliate (Phí {eval.PlatformFeePctApplied:0.#}% + 3k xử lý + 18% KOC/Ads)"
    };

    private static string Truncate(string value, int maxLen)
        => value.Length <= maxLen ? value : $"{value[..maxLen].TrimEnd()}...";

    private static int SafeCeilToInt(decimal value)
    {
        if (value <= 0m) return 0;
        if (value >= int.MaxValue) return int.MaxValue;
        return (int)Math.Ceiling(value);
    }
}
