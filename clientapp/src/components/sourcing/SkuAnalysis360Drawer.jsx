import React, { useEffect, useMemo, useState } from 'react';
import DetailDrawer from '../DetailDrawer';
import Icon from '../Icons';
import ExportButton from '../ExportButton';
import { api, fmtDate, fmtMoney } from '../../api/client';
import { safeHttpUrl } from '../../utils/safety';

const TABS = [
  { id: 'competitors', label: 'Đối thủ & Giá sàn', icon: 'store' },
  { id: 'scenarios', label: '4 Kịch bản & Giả lập', icon: 'calculator' },
  { id: 'bullbear', label: 'Phản biện Bull / Bear', icon: 'gitBranch' },
  { id: 'compliance', label: 'Pháp lý & Hải quan 2026', icon: 'shieldCheck' },
  { id: 'supplier', label: 'NCC & Hành động', icon: 'package' }
];

function getVerdictBadgeClass(verdict) {
  if (verdict === 'NÊN LÀM') return 'success';
  if (verdict === 'COMBO / GOM LÔ') return 'warning';
  return 'danger';
}

function getChannelConfig(channel) {
  switch (channel) {
    case 'ads_landing':
      return {
        label: 'Ads Landing Page',
        platformFeePct: 2,
        infraFeeVnd: 0,
        localShipVnd: 26000,
        defaultAdsPct: 26,
        feeSummary: '2% cổng TT + 0đ hạ tầng'
      };
    case 'shopee_search':
      return {
        label: 'Shopee VN (Phí 2026 + PiShip)',
        platformFeePct: 13.5,
        infraFeeVnd: 3000,
        localShipVnd: 16500,
        defaultAdsPct: 12,
        feeSummary: '13.5% sàn + 3.000đ hạ tầng'
      };
    default:
      return {
        label: 'TikTok Shop / Affiliate',
        platformFeePct: 14,
        infraFeeVnd: 3000,
        localShipVnd: 18000,
        defaultAdsPct: 18,
        feeSummary: '14% sàn + 3.000đ hạ tầng'
      };
  }
}

function buildFallbackSearchLinks(offer) {
  const vnQ = encodeURIComponent(offer?.productName || '');
  const cnQ = encodeURIComponent(offer?.searchKeywordCn || offer?.productName || '');
  return [
    { platform: 'Shopee VN', label: 'Shopee VN', url: `https://shopee.vn/search?keyword=${vnQ}` },
    { platform: 'TikTok Shop', label: 'TikTok Shop', url: `https://www.tiktok.com/search?q=${vnQ}` },
    { platform: 'Lazada VN', label: 'Lazada VN', url: `https://www.lazada.vn/catalog/?q=${vnQ}` },
    { platform: 'Tiki', label: 'Tiki', url: `https://tiki.vn/search?q=${vnQ}` },
    { platform: 'Google Shopping', label: 'Google Shopping', url: `https://www.google.com/search?tbm=shop&q=${vnQ}` },
    { platform: '1688', label: '1688 (Xưởng CN)', url: `https://s.1688.com/selloffer/offer_search.htm?keywords=${cnQ}` },
    { platform: 'Taobao', label: 'Taobao (Trend)', url: `https://s.taobao.com/search?q=${cnQ}` },
    { platform: 'Metric / Kalodata', label: 'Metric / Kalodata', url: `https://metric.vn/search?q=${vnQ}` }
  ];
}

function buildFallbackScenarios(offer, chCfg, returnRatePct) {
  const retailCost = Number(offer.landedCostRetailVnd || offer.activeLandedCostVnd || 0);
  const bulkCost = Number(offer.landedCostBulkVnd || Math.round(retailCost * 0.78));
  const unitSale = Number(offer.targetSalePriceVnd || offer.marketPriceTikTokVn || 199000);
  const r = Math.min(0.45, Math.max(0, Number(returnRatePct || 15) / 100));

  const calc = (cost, sale, feePct, adsPct, infra, ship, ret) => {
    const net = Math.round(
      (sale - cost - sale * (feePct / 100) - infra - ship) * (1 - ret) -
        sale * (adsPct / 100) -
        28000 * ret
    );
    const margin = sale > 0 ? Number(((net / sale) * 100).toFixed(1)) : 0;
    const verdict = net <= 0 ? 'LOẠI' : margin >= 15 ? 'NÊN LÀM' : 'COMBO / GOM LÔ';
    return { net, margin, verdict };
  };

  const s1 = calc(retailCost, unitSale, chCfg.platformFeePct, chCfg.defaultAdsPct, chCfg.infraFeeVnd, chCfg.localShipVnd, r);
  const comboQty = unitSale < 120000 ? 4 : 2;
  const comboCost = Math.round(retailCost * comboQty * 0.94 + 4000);
  const comboSale = Math.round(unitSale * comboQty * 0.92);
  const s2 = calc(comboCost, comboSale, chCfg.platformFeePct, chCfg.defaultAdsPct, chCfg.infraFeeVnd, chCfg.localShipVnd + 2000, Math.max(0.06, r - 0.03));

  const s3 = calc(bulkCost, unitSale, Math.max(10, chCfg.platformFeePct - 1), chCfg.defaultAdsPct, chCfg.infraFeeVnd, chCfg.localShipVnd, Math.max(0.06, r - 0.04));
  const b2bQty = 50;
  const b2bUnitCost = Math.round(bulkCost * 0.92);
  const b2bUnitSale = Math.round(unitSale * 0.76);
  const s4 = calc(b2bUnitCost * b2bQty, b2bUnitSale * b2bQty, 0, 3, 0, 85000, 0.01);

  return [
    {
      code: 'RETAIL_SINGLE',
      title: 'Kịch bản 1 · Bán Lẻ 1 cái (Line nhanh)',
      subtitle: 'Nhập lẻ <50kg, chịu đủ phí sàn + 3.000đ hạ tầng',
      landedCostVnd: retailCost,
      salePriceVnd: unitSale,
      netProfitVnd: s1.net,
      netMarginPct: s1.margin,
      verdict: s1.verdict,
      note: 'Dùng để test thị trường 7 ngày đầu. Dễ âm nếu giá bán dưới 80.000đ.'
    },
    {
      code: 'COMBO_AOV',
      title: `Kịch bản 2 · Combo / Hộp ${comboQty} món (Nâng AOV)`,
      subtitle: 'Chia nhỏ phí ship, phí hạ tầng 3.000đ & tăng giá trị giỏ hàng',
      landedCostVnd: comboCost,
      salePriceVnd: comboSale,
      netProfitVnd: s2.net,
      netMarginPct: s2.margin,
      verdict: s2.verdict,
      note: offer.comboIdea || `Gộp ${comboQty} sp cùng hộp kraft + quà tặng nhỏ để bật từ lỗ/mỏng sang biên >15%.`
    },
    {
      code: 'FORM_E_BULK',
      title: 'Kịch bản 3 · Lô Chính ngạch C/O Form E (>500kg)',
      subtitle: 'Thuế NK 0%, cước 16k–18k/kg, hóa đơn đầu vào VAT 8% hợp lệ',
      landedCostVnd: bulkCost,
      salePriceVnd: unitSale,
      netProfitVnd: s3.net,
      netMarginPct: s3.margin,
      verdict: s3.verdict,
      note: 'Tối ưu giá vốn sâu, đủ điều kiện lên Mall và quyết toán thuế công ty.'
    },
    {
      code: 'B2B_WHOLESALE',
      title: `Kịch bản 4 · Lô B2B Doanh nghiệp (${b2bQty} bộ)`,
      subtitle: 'Cọc 50% trước, không phí sàn 14%, không bom hàng COD',
      landedCostVnd: b2bUnitCost * b2bQty,
      salePriceVnd: b2bUnitSale * b2bQty,
      netProfitVnd: s4.net,
      netMarginPct: s4.margin,
      verdict: s4.verdict,
      note: 'Xuất HĐĐT QinvoiceLite + khắc logo OEM trắng; thu tiền chắc chắn.'
    }
  ];
}

function normalizeList(val) {
  if (!val) return [];
  if (Array.isArray(val)) return val.filter(Boolean);
  if (typeof val === 'string') return [val];
  if (Array.isArray(val.points)) return val.points.filter(Boolean);
  if (Array.isArray(val.items)) return val.items.filter(Boolean);
  return [];
}

export default function SkuAnalysis360Drawer({
  offer,
  onClose,
  cnyRate = 3550,
  mode = 'retail',
  channel = 'tiktok_affiliate',
  returnRatePct = 15,
  deletingId,
  onEdit,
  onDelete,
  onOpenVideo,
  onNavigateModule,
  onCopyText,
  notify
}) {
  const [activeTab, setActiveTab] = useState('competitors');
  const [probeData, setProbeData] = useState(null);
  const [probing, setProbing] = useState(false);
  const [probeError, setProbeError] = useState('');

  // What-If Sandbox controls
  const [packQty, setPackQty] = useState(1);
  const [comboPriceVnd, setComboPriceVnd] = useState(199000);
  const [adsPct, setAdsPct] = useState(() => getChannelConfig(channel).defaultAdsPct);
  const [sandboxReturnPct, setSandboxReturnPct] = useState(15);

  const chCfg = useMemo(() => getChannelConfig(channel), [channel]);

  useEffect(() => {
    setAdsPct(chCfg.defaultAdsPct);
  }, [chCfg]);

  useEffect(() => {
    if (!offer) return;
    setActiveTab('competitors');
    setProbeData(null);
    setProbeError('');

    const unitSale = Number(offer.targetSalePriceVnd || offer.marketPriceTikTokVn || 199000);
    const defaultPack = unitSale < 75000 ? 4 : 1;
    setPackQty(defaultPack);
    setComboPriceVnd(Math.max(30000, Math.round((unitSale * defaultPack * (defaultPack > 1 ? 0.92 : 1)) / 1000) * 1000));
    setAdsPct(chCfg.defaultAdsPct);
    setSandboxReturnPct(Number(returnRatePct) || 15);
  }, [offer?.id]); // eslint-disable-line react-hooks/exhaustive-deps

  function handlePackQtyChange(nextQty) {
    const qty = Math.max(1, Math.min(24, Number(nextQty) || 1));
    setPackQty(qty);
    if (offer) {
      const unitSale = Number(offer.targetSalePriceVnd || offer.marketPriceTikTokVn || 150000);
      const discount = qty >= 10 ? 0.85 : qty >= 4 ? 0.92 : qty >= 2 ? 0.95 : 1;
      setComboPriceVnd(Math.max(20000, Math.round((unitSale * qty * discount) / 1000) * 1000));
    }
  }

  async function handleRunLiveProbe() {
    if (!offer || probing) return;
    setProbing(true);
    setProbeError('');
    try {
      const res = await api.probeCompetitors({
        q: offer.productName,
        category: offer.category
      });
      setProbeData(res);
      notify?.(`Đã quét Live đối thủ & tín hiệu thị trường cho "${offer.skuCode}".`, 'ok');
    } catch (err) {
      const msg = err?.message || 'Không thể quét đối thủ Live lúc này.';
      setProbeError(msg);
      notify?.(msg, 'err');
    } finally {
      setProbing(false);
    }
  }

  const sandboxCalc = useMemo(() => {
    if (!offer) return null;
    const unitLanded = Number(offer.activeLandedCostVnd || offer.landedCostRetailVnd || 0);
    const sampleQty = Number(offer.sampleOrderQtyUsed || offer.multiAngle?.sampleOrderQtyUsed || 1);
    const cnShipUnitVnd =
      sampleQty > 1 && Number(offer.domesticCnShipCny || 0) > 0
        ? Math.round((Number(offer.domesticCnShipCny) * Number(cnyRate || 3550)) / sampleQty)
        : 0;
    const baseUnitWithoutExtraShip = Math.max(500, unitLanded - (packQty > 1 ? Math.round(cnShipUnitVnd * 0.4) : 0));
    const comboPackagingVnd = packQty > 1 ? 4000 : 0;
    const totalLandedVnd = Math.round(baseUnitWithoutExtraShip * packQty + comboPackagingVnd);

    const sale = Math.max(1000, Number(comboPriceVnd || 0));
    const feePct = chCfg.platformFeePct;
    const infra = chCfg.infraFeeVnd;
    const ship = chCfg.localShipVnd + (packQty >= 6 ? 4000 : 0);
    const ret = Math.max(0, Math.min(0.5, Number(sandboxReturnPct || 0) / 100));
    const adsVnd = sale * (Number(adsPct || 0) / 100);
    const platFeeVnd = sale * (feePct / 100);
    const returnShipLoss = 28000 * ret;

    const netProfitVnd = Math.round(
      (sale - totalLandedVnd - platFeeVnd - infra - ship) * (1 - ret) - adsVnd - returnShipLoss
    );
    const netMarginPct = sale > 0 ? Number(((netProfitVnd / sale) * 100).toFixed(1)) : 0;
    const testBudgetVnd = Math.max(1500000, totalLandedVnd * 8);
    const breakEvenOrders = netProfitVnd > 0 ? Math.max(1, Math.ceil(testBudgetVnd / netProfitVnd)) : 0;

    return {
      totalLandedVnd,
      sale,
      platFeeVnd: Math.round(platFeeVnd),
      infra,
      ship,
      adsVnd: Math.round(adsVnd),
      returnLossVnd: Math.round(returnShipLoss + adsVnd * ret),
      netProfitVnd,
      netMarginPct,
      testBudgetVnd,
      breakEvenOrders,
      verdict: netProfitVnd <= 0 ? 'LOẠI' : netMarginPct >= 15 ? 'NÊN LÀM' : 'COMBO / GOM LÔ'
    };
  }, [offer, packQty, comboPriceVnd, adsPct, sandboxReturnPct, chCfg, cnyRate]);

  if (!offer) {
    return <DetailDrawer open={false} onClose={onClose} />;
  }

  const ma = offer.multiAngle || {};
  const sampleQtyUsed =
    offer.sampleOrderQtyUsed || ma.sampleOrderQtyUsed || (Number(offer.moq || 1) > 1 ? Number(offer.moq) : 5);
  const packSizeWarning =
    ma.packSizeWarning ||
    (Number(offer.targetSalePriceVnd || 0) > 0 && Number(offer.targetSalePriceVnd) < 75000
      ? `Cảnh báo đơn giá thấp (${fmtMoney(offer.targetSalePriceVnd)}): Phí hạ tầng sàn 3.000đ + ship 16.5k–18k + hoàn COD 28.000đ dễ ăn mòn toàn bộ lãi đơn lẻ. Nên đóng Combo 3–6 món nâng AOV > 150.000đ.`
      : null);

  const competitors =
    Array.isArray(ma.competitors) && ma.competitors.length > 0
      ? ma.competitors
      : [
          {
            competitorName: `Shop Mall Ngành ${offer.category}`,
            channel: 'Shopee Mall',
            priceRange: `${fmtMoney(Math.round((offer.marketPriceTikTokVn || offer.targetSalePriceVnd) * 1.08))} – ${fmtMoney(Math.round((offer.marketPriceTikTokVn || offer.targetSalePriceVnd) * 1.25))}`,
            packSpec: 'Hộp màu chính hãng + Tem BH',
            theirStrength: 'Độ tin cậy Mall cao, sẵn đánh giá 4.9★ & traffic Search tự nhiên.',
            ourAngle: offer.comboIdea || 'Bán combo 2-3 món tặng phụ kiện, giá mềm hơn Mall 12–15%.'
          },
          {
            competitorName: 'Shop Viral TikTok / KOC',
            channel: 'TikTok Shop',
            priceRange: `${fmtMoney(offer.marketPriceTikTokVn || offer.targetSalePriceVnd)}`,
            packSpec: '1 chiếc / túi zip tiêu chuẩn',
            theirStrength: 'Video demo ngắn bắt mắt, đẩy KOC Affiliate hoa hồng 15%.',
            ourAngle: 'Quay video test độ bền thật + chèn HDSD tiếng Việt & QR bảo hành.'
          },
          {
            competitorName: 'Tổng kho Xả lẻ Miền Bắc',
            channel: 'Shopee / Lazada',
            priceRange: `${fmtMoney(Math.round((offer.marketPriceTikTokVn || offer.targetSalePriceVnd) * 0.85))}`,
            packSpec: 'Hàng rời không hộp, chất lượng mỏng hơn',
            theirStrength: 'Giá đáy sàn, kho sẵn giao 24h.',
            ourAngle: 'Tránh đấu giá trực tiếp; nâng cấp đóng hộp kraft OEM trắng + bảo hành 1 đổi 1.'
          }
        ];

  const liveSearchLinks =
    Array.isArray(ma.liveSearchLinks) && ma.liveSearchLinks.length > 0
      ? ma.liveSearchLinks
      : buildFallbackSearchLinks(offer);

  const scenarios =
    Array.isArray(ma.scenarios) && ma.scenarios.length > 0
      ? ma.scenarios
      : buildFallbackScenarios(offer, chCfg, returnRatePct);

  const bullPoints =
    normalizeList(ma.bullCase).length > 0
      ? normalizeList(ma.bullCase)
      : normalizeList(ma.bullPoints).length > 0
      ? normalizeList(ma.bullPoints)
      : offer.strengths || [];

  const bearPoints =
    normalizeList(ma.bearCase).length > 0
      ? normalizeList(ma.bearCase)
      : normalizeList(ma.bearPoints).length > 0
      ? normalizeList(ma.bearPoints)
      : offer.weaknesses || [];

  const goCriteria =
    normalizeList(ma.goCriteria || ma.goThreshold).length > 0
      ? normalizeList(ma.goCriteria || ma.goThreshold)
      : [
          `Biên lãi ròng thực >= 15% (hiện đạt ${Number(offer.netMarginPct || 0).toFixed(1)}%) và hệ số giá >= 1.95x.`,
          `Test 10 mẫu qua TikTok/Shopee đạt CTR >= 2.5% & tỷ lệ hoàn COD thực tế <= 12%.`,
          `Xưởng ${offer.supplierName} cam kết đóng chống sốc & giữ giá khi nâng MOQ lên 50–100.`
        ];

  const noGoCriteria =
    normalizeList(ma.stopLossCriteria || ma.noGoCriteria || ma.noGoThreshold).length > 0
      ? normalizeList(ma.stopLossCriteria || ma.noGoCriteria || ma.noGoThreshold)
      : [
          `Tổng kho VN bán phá giá thấp hơn Landed Cost nhập lẻ (${fmtMoney(offer.landedCostRetailVnd)}).`,
          `Chi phí Ads vượt 22% doanh thu hoặc tỷ lệ hoàn COD > 18% làm lãi ròng âm.`,
          `Lỗi ngoại quan/pin/vỡ trong lô mẫu > 5% nhưng xưởng từ chối đổi bù.`
        ];

  const buyerPainPoints =
    Array.isArray(ma.buyerPainPoints) && ma.buyerPainPoints.length > 0
      ? ma.buyerPainPoints
      : [
          {
            complaint: '1–2★: Giao hàng móp hộp, trầy xước do đóng túi nilon mỏng.',
            counterMove: 'Bọc xốp hơi + hộp carton 3 lớp riêng, tăng cảm giác quà tặng cao cấp.'
          },
          {
            complaint: '1–2★: Hướng dẫn toàn tiếng Trung, khách không biết cách lắp/dùng.',
            counterMove: 'Chèn thiệp HDSD tiếng Việt + mã QR video 30 giây & tem bảo hành MiniStamp.'
          },
          {
            complaint: '1–2★: Ảnh quảng cáo quá lung linh, màu sắc/độ dày thực tế bị hụt hẫng.',
            counterMove: 'Quay clip ánh sáng tự nhiên không filter, cam kết hoàn tiền nếu sai mô tả.'
          }
        ];

  const compOps = ma.complianceOps || {};
  const safeSourceLink = safeHttpUrl(offer.sourceUrl);
  const safeTikTokLink = safeHttpUrl(offer.tikTokBenchmarkUrl);

  const subHeaderNode = (
    <>
      {/* Sticky 4-KPI Executive Bar */}
      <div className="drawer-kpi-strip" aria-label="Tóm tắt 4 chỉ số cốt lõi SKU">
        <div className="drawer-kpi-box">
          <span className="kv-label">Giá vốn Lẻ / Lô (&gt;500kg)</span>
          <div className="mono tnum" style={{ fontWeight: 800, fontSize: 14, color: 'var(--text)' }}>
            {fmtMoney(offer.landedCostRetailVnd)} <span className="muted">/</span>{' '}
            <span style={{ color: 'var(--brand)' }}>{fmtMoney(offer.landedCostBulkVnd)}</span>
          </div>
          <span className="muted" style={{ fontSize: 10.8 }}>
            {offer.factoryPriceCny > 0
              ? `Chia ship nội địa TQ theo lô mẫu ${sampleQtyUsed} cái`
              : `Tổng kho VN · MOQ ${offer.moq} cái`}
          </span>
        </div>

        <div className="drawer-kpi-box">
          <span className="kv-label">Giá sàn VN / Mục tiêu</span>
          <div className="mono tnum" style={{ fontWeight: 800, fontSize: 14, color: 'var(--text)' }}>
            {fmtMoney(offer.marketPriceTikTokVn)} / {fmtMoney(offer.targetSalePriceVnd)}
          </div>
          <span className="muted tnum" style={{ fontSize: 10.8 }}>
            Hệ số giá: <strong style={{ color: 'var(--brand)' }}>{Number(offer.priceMultiple || 0).toFixed(2)}x</strong> · Biên gộp {Number(offer.grossMarginPct || 0).toFixed(1)}%
          </span>
        </div>

        <div className="drawer-kpi-box">
          <span className="kv-label">Lãi ròng &amp; Biên ròng ({getSafeReturnRateLabel(returnRatePct)})</span>
          <div
            className="mono tnum"
            style={{ fontWeight: 800, fontSize: 14.5, color: Number(offer.netProfitVnd || 0) >= 0 ? 'var(--ok)' : 'var(--err)' }}
          >
            {Number(offer.netProfitVnd || 0) > 0 ? '+' : ''}
            {fmtMoney(offer.netProfitVnd)} ({Number(offer.netMarginPct || 0).toFixed(1)}%)
          </div>
          <span className="muted" style={{ fontSize: 10.8 }}>
            {offer.platformFeePctApplied
              ? `Phí sàn ${Number(offer.platformFeePctApplied).toFixed(1)}% + ${fmtMoney(offer.fixedOrderFeeVnd || 0)} hạ tầng`
              : `Gồm ${chCfg.feeSummary}`}
          </span>
        </div>

        <div className="drawer-kpi-box">
          <span className="kv-label">Kênh tối ưu &amp; Đánh giá</span>
          <div className="row" style={{ gap: 6, marginTop: 1 }}>
            <span className={`badge ${getVerdictBadgeClass(offer.verdict)}`}>{offer.verdict}</span>
            <span className="muted" style={{ fontSize: 11, fontWeight: 600 }}>
              {(offer.bestPlatforms || [])[0] || chCfg.label}
            </span>
          </div>
          <span className="muted" style={{ fontSize: 10.8 }}>
            {mode === 'bulk' ? 'Chế độ Lô >500kg' : mode === 'vn_warehouse' ? 'Tổng kho / Cont' : 'Chế độ Nhập lẻ'}
          </span>
        </div>
      </div>

      {/* Sticky 5-Tab Navigation */}
      <div className="drawer-tabs" role="tablist" aria-label="Phân tích 360 độ đa góc nhìn">
        {TABS.map((t) => (
          <button
            key={t.id}
            type="button"
            role="tab"
            aria-selected={activeTab === t.id}
            className={`drawer-tab ${activeTab === t.id ? 'active' : ''}`}
            onClick={() => setActiveTab(t.id)}
          >
            <Icon name={t.icon} size={13} />
            <span>{t.label}</span>
          </button>
        ))}
      </div>
    </>
  );

  return (
    <DetailDrawer
      open={Boolean(offer)}
      onClose={onClose}
      size="xl"
      eyebrow={offer.skuCode}
      title={offer.productName}
      subtitle={`${offer.category} · ${offer.subNiche || 'Phân tích 360° Đa góc nhìn'} · Cân nặng ${offer.weightKg}kg`}
      badge={<span className={`badge ${getVerdictBadgeClass(offer.verdict)}`}>{offer.verdict}</span>}
      subHeader={subHeaderNode}
      footer={
        <>
          <button
            type="button"
            className="btn danger-ghost sm"
            disabled={deletingId === offer.id}
            onClick={() => onDelete?.(offer)}
          >
            <Icon name="trash" size={14} />
            <span>{deletingId === offer.id ? 'Đang xóa...' : 'Xóa SKU'}</span>
          </button>
          <button type="button" className="btn ghost sm" onClick={() => onEdit?.(offer)}>
            <Icon name="edit" size={14} />
            <span>Chỉnh sửa SKU</span>
          </button>
          <ExportButton
            label="Tải Báo cáo 360° (.pdf)"
            iconName="printer"
            className="btn ghost sm"
            url={() =>
              api.export.skuReportPdfUrl(offer.id, {
                cnyRate,
                mode,
                channel,
                returnRatePct
              })
            }
            fallbackName={`DropshipOpsVN-BaoCao-${offer.skuCode || offer.id}.pdf`}
            notify={notify}
          />
          <button type="button" className="btn sm" onClick={() => onOpenVideo?.(offer.skuCode)}>
            <Icon name="play" size={14} />
            <span>Tạo Kịch bản &amp; Render Video</span>
          </button>
        </>
      }
    >
      {/* ── TAB 1: Đối thủ & Giá sàn ─────────────────────────────────────────── */}
      {activeTab === 'competitors' && (
        <>
          {packSizeWarning && (
            <div
              className="pain-card"
              role="alert"
              style={{ background: '#fff7ed', borderColor: '#fed7aa', borderLeftColor: '#ea580c' }}
            >
              <div className="row" style={{ gap: 7, fontWeight: 700, color: '#9a3412', fontSize: 12.8 }}>
                <Icon name="alertTriangle" size={15} />
                <span>Cảnh báo Quy cách Đóng gói &amp; Phí Hạ tầng 3.000đ</span>
              </div>
              <div style={{ fontSize: 12.5, color: '#7c2d12', lineHeight: 1.45 }}>{packSizeWarning}</div>
            </div>
          )}

          <div className="drawer-section" style={{ background: '#fff' }}>
            <div className="drawer-section-title">
              <span>Bảng Đối thủ Thực tế tại Việt Nam</span>
              <span className="badge info">{competitors.length} nhóm đối thủ</span>
            </div>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
              {competitors.map((c, idx) => (
                <div
                  key={idx}
                  style={{
                    border: '1px solid var(--border)',
                    borderRadius: 10,
                    padding: '12px 14px',
                    background: 'var(--surface-subtle)',
                    display: 'flex',
                    flexDirection: 'column',
                    gap: 8
                  }}
                >
                  <div className="row" style={{ justifyContent: 'space-between', alignItems: 'flex-start', gap: 10, flexWrap: 'wrap' }}>
                    <div style={{ minWidth: 0, flex: 1 }}>
                      <div className="row" style={{ gap: 7, flexWrap: 'wrap', marginBottom: 3 }}>
                        <strong style={{ fontSize: 13.5, color: 'var(--text)' }}>
                          {c.competitorName || c.name || c.shopName || 'Đối thủ VN'}
                        </strong>
                        <span className="badge secondary" style={{ fontSize: 10.5 }}>
                          {c.channel || c.platform || 'Shopee/TikTok'}
                        </span>
                        {c.isMall && <span className="badge primary" style={{ fontSize: 10 }}>Mall</span>}
                      </div>
                      <div className="muted" style={{ fontSize: 11.8 }}>
                        Quy cách: <strong style={{ color: 'var(--text-secondary)' }}>{c.typicalPackSize || c.packSpec || c.packaging || 'Tiêu chuẩn'}</strong>
                        {c.monthlyDemandSignal ? ` · ${c.monthlyDemandSignal}` : ''}
                      </div>
                    </div>
                    <div style={{ textAlign: 'right' }}>
                      <div className="kv-label">Khoảng giá thực tế</div>
                      <div className="mono tnum" style={{ fontWeight: 800, fontSize: 13.5, color: 'var(--brand)' }}>
                        {c.priceRangeLabel || c.priceRange || c.priceRangeVnd || (c.minPriceVnd ? `${fmtMoney(c.minPriceVnd)} – ${fmtMoney(c.maxPriceVnd)}` : fmtMoney(offer.marketPriceTikTokVn))}
                      </div>
                    </div>
                  </div>
                  <div className="angle-grid-2">
                    <div style={{ background: '#fff', border: '1px solid var(--border)', borderRadius: 8, padding: '8px 10px', fontSize: 12, lineHeight: 1.45 }}>
                      <div style={{ fontSize: 10.5, fontWeight: 700, textTransform: 'uppercase', color: 'var(--text-muted)', marginBottom: 2 }}>
                        Lợi thế đối thủ
                      </div>
                      <div style={{ color: 'var(--text-secondary)' }}>
                        {c.edgeOverUs || c.theirStrength || c.strength || c.advantage || 'Traffic sàn sẵn'}
                      </div>
                    </div>
                    <div style={{ background: '#ecfdf5', border: '1px solid #a7f3d0', borderRadius: 8, padding: '8px 10px', fontSize: 12, lineHeight: 1.45 }}>
                      <div style={{ fontSize: 10.5, fontWeight: 700, textTransform: 'uppercase', color: '#065f46', marginBottom: 2 }}>
                        Khe hở ta đánh vào
                      </div>
                      <div style={{ color: '#064e3b', fontWeight: 600 }}>
                        {c.weaknessToExploit || c.ourAngle || c.gapToAttack || c.counterMove || c.ourOpportunity || 'Đánh combo AOV + QR bảo hành'}
                      </div>
                    </div>
                  </div>
                </div>
              ))}
            </div>
          </div>

          {Array.isArray(offer.platformBenchmarks) && offer.platformBenchmarks.length > 0 && (
            <div className="drawer-section" style={{ background: '#fff' }}>
              <div className="drawer-section-title">
                <span>Bậc thang Giá 6 Nền tảng (1688 ➔ Tổng kho VN)</span>
                <span className="muted" style={{ textTransform: 'none', fontWeight: 500 }}>
                  {offer.platformBenchmarks.length} điểm đối chiếu
                </span>
              </div>
              <div className="angle-grid-3">
                {offer.platformBenchmarks.map((pb, idx) => (
                  <div
                    key={idx}
                    style={{
                      border: '1px solid var(--border)',
                      borderRadius: 10,
                      padding: '11px 12px',
                      background: 'var(--surface-subtle)',
                      display: 'flex',
                      flexDirection: 'column',
                      justifyContent: 'space-between',
                      gap: 6
                    }}
                  >
                    <div>
                      <div className="row" style={{ justifyContent: 'space-between', gap: 6 }}>
                        <strong style={{ fontSize: 12.5, color: 'var(--text)' }}>{pb.platformName}</strong>
                      </div>
                      <div className="muted" style={{ fontSize: 11 }}>{pb.roleLabel}</div>
                    </div>
                    <div className="row" style={{ justifyContent: 'space-between', alignItems: 'baseline' }}>
                      <span className="mono tnum" style={{ fontWeight: 800, fontSize: 14, color: 'var(--brand)' }}>
                        {fmtMoney(pb.estimatedPriceVnd)}
                      </span>
                      <span className="muted" style={{ fontSize: 10.5 }}>{pb.leadTimeLabel}</span>
                    </div>
                    <div>
                      <span className="badge info" style={{ fontSize: 10, marginBottom: 4 }}>{pb.trustLevel}</span>
                      <div style={{ fontSize: 11.2, color: 'var(--text-secondary)', lineHeight: 1.4 }}>{pb.note}</div>
                    </div>
                  </div>
                ))}
              </div>
            </div>
          )}

          {/* Tra cứu Đối thủ Live (Đa nguồn) */}
          <div className="drawer-section" style={{ background: '#fff' }}>
            <div className="drawer-section-title">
              <span>Tra cứu Đối thủ Live (Đa nguồn 8 Sàn &amp; Tin tức RSS)</span>
              <button
                type="button"
                className="btn xs"
                onClick={handleRunLiveProbe}
                disabled={probing}
              >
                <Icon name={probing ? 'refresh' : 'globe'} size={13} />
                <span>{probing ? 'Đang quét Live...' : 'Quét tin & đối thủ Live'}</span>
              </button>
            </div>

            <div className="row" style={{ gap: 7, flexWrap: 'wrap', marginBottom: 10 }}>
              {liveSearchLinks.map((lnk, idx) => {
                const href = safeHttpUrl(lnk.url);
                if (!href) return null;
                return (
                  <a
                    key={idx}
                    href={href}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="btn ghost xs"
                  >
                    <Icon name="externalLink" size={12} />
                    <span>{lnk.label || lnk.platform}</span>
                  </a>
                );
              })}
            </div>

            {probeError && (
              <div className="login-error-alert" style={{ marginBottom: 10 }}>
                <Icon name="alertTriangle" size={14} />
                <span>{probeError}</span>
              </div>
            )}

            {probeData ? (
              <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
                {Array.isArray(probeData.liveSignals) && probeData.liveSignals.length > 0 ? (
                  <div className="angle-grid-2">
                    {probeData.liveSignals.map((sig, idx) => {
                      const sigUrl = safeHttpUrl(sig.articleUrl || sig.url || sig.link);
                      return (
                        <div
                          key={idx}
                          style={{
                            border: '1px solid var(--border)',
                            borderRadius: 9,
                            padding: '10px 12px',
                            background: 'var(--surface-subtle)',
                            display: 'flex',
                            flexDirection: 'column',
                            justifyContent: 'space-between',
                            gap: 6
                          }}
                        >
                          <div>
                            <div className="row" style={{ justifyContent: 'space-between', marginBottom: 4 }}>
                              <span className="badge primary" style={{ fontSize: 10 }}>
                                {sig.sourceName || sig.source || 'Google News RSS'}
                              </span>
                              <span className="muted mono" style={{ fontSize: 10 }}>
                                {fmtDate(sig.publishedAtUtc || sig.publishedAt)}
                              </span>
                            </div>
                            <div style={{ fontWeight: 700, fontSize: 12.2, lineHeight: 1.4 }}>{sig.title}</div>
                          </div>
                          {sigUrl && (
                            <div>
                              <a href={sigUrl} target="_blank" rel="noopener noreferrer" className="btn ghost xs">
                                <Icon name="externalLink" size={11} />
                                <span>Đọc bài</span>
                              </a>
                            </div>
                          )}
                        </div>
                      );
                    })}
                  </div>
                ) : (
                  <div className="muted" style={{ fontSize: 12 }}>
                    Đã kiểm tra luồng RSS cho "{offer.productName}". Không có tin cảnh báo mới; dùng 8 nút tìm kiếm trực tiếp phía trên để soi shop đang chạy Ads.
                  </div>
                )}
              </div>
            ) : (
              <div className="muted" style={{ fontSize: 12 }}>
                Nhấn <strong>Quét tin &amp; đối thủ Live</strong> để gọi trực tiếp API quét tín hiệu thị trường &amp; giá đối thủ cho từ khóa này.
              </div>
            )}
          </div>
        </>
      )}

      {/* ── TAB 2: 4 Kịch bản P&L & Giả lập ──────────────────────────────────── */}
      {activeTab === 'scenarios' && (
        <>
          <div className="drawer-section" style={{ background: '#fff' }}>
            <div className="drawer-section-title">
              <span>Ma trận 4 Kịch bản P&amp;L (Đổi quy cách / Line là Đổi màu Lãi)</span>
              <span className="badge primary">{chCfg.label}</span>
            </div>
            <div className="scenario-grid">
              {scenarios.map((sc, idx) => {
                const net = Number(sc.netProfitPerOrderVnd ?? sc.netProfitVnd ?? 0);
                const margin = Number(sc.netMarginPct ?? 0);
                const unitCost = sc.unitLandedCostVnd ?? sc.landedCostVnd ?? 0;
                const packLabel = sc.packSize ? `${sc.packSize} sp/đơn` : sc.subtitle;
                const isGreen = net > 0 && margin >= 15;
                return (
                  <div
                    key={sc.scenarioCode || sc.code || idx}
                    style={{
                      border: `1px solid ${isGreen ? '#a7f3d0' : net > 0 ? '#fde68a' : '#fecdd3'}`,
                      background: isGreen ? '#f0fdf4' : net > 0 ? '#fffbeb' : '#fff1f2',
                      borderRadius: 11,
                      padding: '12px 14px',
                      display: 'flex',
                      flexDirection: 'column',
                      justifyContent: 'space-between',
                      gap: 8
                    }}
                  >
                    <div>
                      <div className="row" style={{ justifyContent: 'space-between', gap: 6, marginBottom: 4 }}>
                        <strong style={{ fontSize: 13, color: 'var(--text)' }}>{sc.title || sc.name}</strong>
                        <span className={`badge ${getVerdictBadgeClass(sc.verdict || (isGreen ? 'NÊN LÀM' : net > 0 ? 'COMBO / GOM LÔ' : 'LOẠI'))}`}>
                          {sc.verdict || (isGreen ? 'NÊN LÀM' : net > 0 ? 'COMBO / GOM LÔ' : 'LOẠI')}
                        </span>
                      </div>
                      {packLabel && <div className="muted" style={{ fontSize: 11.5 }}>{packLabel}</div>}
                    </div>

                    <div
                      style={{
                        display: 'grid',
                        gridTemplateColumns: 'repeat(3, minmax(0, 1fr))',
                        gap: 8,
                        background: '#fff',
                        borderRadius: 8,
                        border: '1px solid var(--border)',
                        padding: '8px 10px'
                      }}
                    >
                      <div>
                        <div className="kv-label">{sc.packSize && sc.packSize > 1 ? 'Giá vốn / sp' : 'Giá vốn'}</div>
                        <div className="mono tnum" style={{ fontWeight: 700, fontSize: 12.2 }}>
                          {fmtMoney(unitCost)}
                        </div>
                      </div>
                      <div>
                        <div className="kv-label">Giá bán đơn</div>
                        <div className="mono tnum" style={{ fontWeight: 700, fontSize: 12.2 }}>
                          {fmtMoney(sc.salePriceVnd)}
                        </div>
                      </div>
                      <div>
                        <div className="kv-label">Lãi ròng / Biên</div>
                        <div
                          className="mono tnum"
                          style={{ fontWeight: 800, fontSize: 12.2, color: net > 0 ? 'var(--ok)' : 'var(--err)' }}
                        >
                          {net > 0 ? '+' : ''}{fmtMoney(net)} ({margin.toFixed(1)}%)
                        </div>
                      </div>
                    </div>

                    {(sc.keyInsight || sc.note) && (
                      <div style={{ fontSize: 11.8, color: 'var(--text-secondary)', lineHeight: 1.4 }}>
                        {sc.keyInsight || sc.note}
                      </div>
                    )}
                  </div>
                );
              })}
            </div>
          </div>

          {/* Bộ Giả lập Nhanh (What-If Sandbox) */}
          {sandboxCalc && (
            <div className="drawer-section" style={{ background: '#fff' }}>
              <div className="drawer-section-title">
                <span>Bộ Giả lập Nhanh (What-If Sandbox — Tính tức thì)</span>
                <span className={`badge ${getVerdictBadgeClass(sandboxCalc.verdict)}`}>{sandboxCalc.verdict}</span>
              </div>

              <div className="angle-grid-2" style={{ marginBottom: 14 }}>
                <div className="drawer-section" style={{ padding: '10px 12px' }}>
                  <div className="row" style={{ justifyContent: 'space-between', marginBottom: 4 }}>
                    <label htmlFor="sb-pack" style={{ margin: 0 }}>Số SP / Combo</label>
                    <strong className="mono tnum" style={{ color: 'var(--brand)' }}>{packQty} cái</strong>
                  </div>
                  <input
                    id="sb-pack"
                    type="range"
                    min={1}
                    max={24}
                    step={1}
                    value={packQty}
                    onChange={(e) => handlePackQtyChange(e.target.value)}
                  />
                </div>

                <div className="drawer-section" style={{ padding: '10px 12px' }}>
                  <div className="row" style={{ justifyContent: 'space-between', marginBottom: 4 }}>
                    <label htmlFor="sb-price" style={{ margin: 0 }}>Giá bán Combo (đ)</label>
                    <strong className="mono tnum" style={{ color: 'var(--brand)' }}>{fmtMoney(comboPriceVnd)}</strong>
                  </div>
                  <input
                    id="sb-price"
                    type="range"
                    min={packQty === 1 ? 5000 : 25000}
                    max={Math.max(1500000, Math.round((offer.targetSalePriceVnd || 200000) * Math.max(12, packQty)))}
                    step={5000}
                    value={Math.max(packQty === 1 ? 5000 : 25000, comboPriceVnd)}
                    onChange={(e) => setComboPriceVnd(Number(e.target.value))}
                  />
                </div>

                <div className="drawer-section" style={{ padding: '10px 12px' }}>
                  <div className="row" style={{ justifyContent: 'space-between', marginBottom: 4 }}>
                    <label htmlFor="sb-ads" style={{ margin: 0 }}>Phí Ads / KOC (%)</label>
                    <strong className="mono tnum" style={{ color: 'var(--brand)' }}>{adsPct}%</strong>
                  </div>
                  <input
                    id="sb-ads"
                    type="range"
                    min={0}
                    max={40}
                    step={1}
                    value={adsPct}
                    onChange={(e) => setAdsPct(Number(e.target.value))}
                  />
                </div>

                <div className="drawer-section" style={{ padding: '10px 12px' }}>
                  <div className="row" style={{ justifyContent: 'space-between', marginBottom: 4 }}>
                    <label htmlFor="sb-ret" style={{ margin: 0 }}>Tỷ lệ hoàn COD (%)</label>
                    <strong className="mono tnum" style={{ color: 'var(--brand)' }}>{sandboxReturnPct}%</strong>
                  </div>
                  <input
                    id="sb-ret"
                    type="range"
                    min={0}
                    max={40}
                    step={1}
                    value={sandboxReturnPct}
                    onChange={(e) => setSandboxReturnPct(Number(e.target.value))}
                  />
                </div>
              </div>

              <div className="econ-bar" style={{ marginBottom: 0 }}>
                <div className="econ-bar-item">
                  <span className="econ-bar-label">Giá vốn Combo ({packQty} sp)</span>
                  <strong className="mono tnum" style={{ fontSize: 15 }}>{fmtMoney(sandboxCalc.totalLandedVnd)}</strong>
                  <span className="muted" style={{ fontSize: 11 }}>
                    Phí sàn {fmtMoney(sandboxCalc.platFeeVnd)} + {fmtMoney(sandboxCalc.infra)} hạ tầng
                  </span>
                </div>
                <div className="econ-bar-item">
                  <span className="econ-bar-label">Lãi ròng / Đơn Combo</span>
                  <strong
                    className="mono tnum"
                    style={{ fontSize: 16, color: sandboxCalc.netProfitVnd > 0 ? 'var(--ok)' : 'var(--err)' }}
                  >
                    {sandboxCalc.netProfitVnd > 0 ? '+' : ''}{fmtMoney(sandboxCalc.netProfitVnd)}
                  </strong>
                  <span className="muted" style={{ fontSize: 11 }}>
                    Ads {fmtMoney(sandboxCalc.adsVnd)} · Hoàn COD -{fmtMoney(sandboxCalc.returnLossVnd)}
                  </span>
                </div>
                <div className="econ-bar-item">
                  <span className="econ-bar-label">Biên lãi ròng %</span>
                  <strong
                    className="mono tnum"
                    style={{
                      fontSize: 16,
                      color: sandboxCalc.netMarginPct >= 15 ? 'var(--ok)' : sandboxCalc.netMarginPct > 0 ? 'var(--warn)' : 'var(--err)'
                    }}
                  >
                    {sandboxCalc.netMarginPct.toFixed(1)}%
                  </strong>
                  <span className="muted" style={{ fontSize: 11 }}>Ngưỡng sống còn: &gt;= 15%</span>
                </div>
                <div className="econ-bar-item">
                  <span className="econ-bar-label">Hòa vốn lô test ({fmtMoney(sandboxCalc.testBudgetVnd)})</span>
                  <strong className="mono tnum" style={{ fontSize: 16, color: 'var(--brand)' }}>
                    {sandboxCalc.breakEvenOrders > 0 ? `${sandboxCalc.breakEvenOrders} đơn` : 'Không hòa vốn'}
                  </strong>
                  <span className="muted" style={{ fontSize: 11 }}>Kênh: {chCfg.label}</span>
                </div>
              </div>
            </div>
          )}
        </>
      )}

      {/* ── TAB 3: Phản biện 2 Chiều (Bull vs Bear) ──────────────────────────── */}
      {activeTab === 'bullbear' && (
        <>
          <div className="angle-grid-2">
            <div className="bull-card">
              <div className="row" style={{ justifyContent: 'space-between' }}>
                <strong style={{ color: '#065f46', fontSize: 13.5, display: 'flex', alignItems: 'center', gap: 6 }}>
                  <Icon name="trendingUp" size={16} />
                  <span>Luận điểm NÊN ĐÁNH — Bull Case</span>
                </strong>
                <span className="badge success">{bullPoints.length} luận điểm</span>
              </div>
              <ul style={{ margin: 0, paddingLeft: 18, fontSize: 12.5, color: '#064e3b', display: 'flex', flexDirection: 'column', gap: 6, lineHeight: 1.45 }}>
                {bullPoints.map((pt, idx) => <li key={idx}>{pt}</li>)}
              </ul>
            </div>

            <div className="bear-card">
              <div className="row" style={{ justifyContent: 'space-between' }}>
                <strong style={{ color: '#9f1239', fontSize: 13.5, display: 'flex', alignItems: 'center', gap: 6 }}>
                  <Icon name="alertTriangle" size={16} />
                  <span>Luận điểm PHẢN BIỆN &amp; CẠM BẪY — Bear Case</span>
                </strong>
                <span className="badge danger">{bearPoints.length} cảnh báo</span>
              </div>
              <ul style={{ margin: 0, paddingLeft: 18, fontSize: 12.5, color: '#881337', display: 'flex', flexDirection: 'column', gap: 6, lineHeight: 1.45 }}>
                {bearPoints.map((pt, idx) => <li key={idx}>{pt}</li>)}
              </ul>
            </div>
          </div>

          <div className="drawer-section" style={{ background: '#fff' }}>
            <div className="drawer-section-title">Ngưỡng Quyết định Định lượng (Go / No-Go Gate)</div>
            <div className="angle-grid-2">
              <div style={{ background: '#f0fdf4', border: '1px solid #bbf7d0', borderRadius: 9, padding: '11px 13px' }}>
                <div style={{ fontWeight: 800, fontSize: 12.5, color: 'var(--ok)', marginBottom: 6 }}>
                  Điều kiện XUỐNG TIỀN (Go)
                </div>
                <ul style={{ margin: 0, paddingLeft: 17, fontSize: 12.2, display: 'flex', flexDirection: 'column', gap: 5, lineHeight: 1.45 }}>
                  {goCriteria.map((g, idx) => <li key={idx}>{g}</li>)}
                </ul>
              </div>
              <div style={{ background: '#fef2f2', border: '1px solid #fecaca', borderRadius: 9, padding: '11px 13px' }}>
                <div style={{ fontWeight: 800, fontSize: 12.5, color: 'var(--err)', marginBottom: 6 }}>
                  Điều kiện CẮT LỖ / BỎ NGAY (No-Go)
                </div>
                <ul style={{ margin: 0, paddingLeft: 17, fontSize: 12.2, display: 'flex', flexDirection: 'column', gap: 5, lineHeight: 1.45 }}>
                  {noGoCriteria.map((ng, idx) => <li key={idx}>{ng}</li>)}
                </ul>
              </div>
            </div>
          </div>

          <div className="drawer-section" style={{ background: '#fff' }}>
            <div className="drawer-section-title">
              <span>Nỗi đau Khách hàng 1–2★ trên đối thủ &amp; Đòn phản công</span>
              <span className="badge warning">{buyerPainPoints.length} điểm nghẽn</span>
            </div>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 9 }}>
              {buyerPainPoints.map((pp, idx) => (
                <div key={idx} className="pain-card">
                  <div className="row" style={{ justifyContent: 'space-between', gap: 6 }}>
                    <div style={{ fontSize: 12.2, fontWeight: 700, color: '#92400e' }}>
                      {pp.complaint || pp.painPoint || pp.issue}
                    </div>
                    {pp.frequencyLabel && (
                      <span className="badge warning" style={{ fontSize: 10 }}>{pp.frequencyLabel}</span>
                    )}
                  </div>
                  <div style={{ fontSize: 12.3, color: 'var(--text)', lineHeight: 1.45 }}>
                    <strong style={{ color: 'var(--brand)' }}>Đòn phản công:</strong>{' '}
                    {pp.winningCounterMove || pp.counterMove || pp.solution || pp.action}
                  </div>
                </div>
              ))}
            </div>
          </div>
        </>
      )}

      {/* ── TAB 4: Pháp lý, Hải quan & Vận hành 2026 ─────────────────────────── */}
      {activeTab === 'compliance' && (
        <div className="angle-grid-2">
          <div className="drawer-section" style={{ background: '#fff' }}>
            <div className="drawer-section-title">Mã HS Tham chiếu &amp; Thuế NK 2026</div>
            <div className="kv-grid">
              <div>
                <div className="kv-label">Mã HS Code tham chiếu</div>
                <div className="kv-val mono" style={{ color: 'var(--brand)' }}>
                  {compOps.hsCodeHint || compOps.hsCode || 'Đang tra biểu HS 2026 (nhóm 85xx / 39xx / 95xx)'}
                </div>
              </div>
              <div>
                <div className="kv-label">Thuế GTGT Nhập khẩu</div>
                <div className="kv-val mono">{compOps.importVatPct ? `${compOps.importVatPct}%` : '8% (Nghị quyết giảm VAT) / 10%'}</div>
              </div>
              <div style={{ gridColumn: '1 / -1' }}>
                <div className="kv-label">Thuế NK MFN vs ACFTA (C/O Form E 0%)</div>
                <div className="kv-val" style={{ color: 'var(--text)' }}>
                  {compOps.importDutyMfnVsFormE || compOps.mfnDutyNote || compOps.coFormENote || 'MFN 10%–25% vs C/O Form E (0% nếu đủ chuẩn xuất xứ & chuyển khoản TT)'}
                </div>
              </div>
            </div>
          </div>

          <div className="drawer-section" style={{ background: '#fff' }}>
            <div className="drawer-section-title">Kiểm tra Chuyên ngành &amp; Nhãn phụ NĐ 43</div>
            <div style={{ fontSize: 12.5, lineHeight: 1.5, marginBottom: 8 }}>
              <strong>Kiểm tra chuyên ngành:</strong>{' '}
              {compOps.specializedInspection ||
                (offer.category.includes('Mẹ & Bé') || offer.category.includes('Đồ chơi')
                  ? 'Bắt buộc hợp quy CR (QCVN 3:2019/BKHCN cho đồ chơi / BPA-free).'
                  : offer.category.includes('Công nghệ') || offer.category.includes('Smart Home')
                  ? 'Kiểm tra an toàn điện, dán nhãn năng lượng nếu dùng điện lưới 220V; ưu tiên USB 5V.'
                  : 'Hàng tiêu dùng thông thường: kiểm tra chất lượng & nhãn phụ tiếng Việt theo NĐ 43/2017.')}
            </div>
            <div className="muted" style={{ fontSize: 12 }}>
              Bắt buộc dán nhãn phụ tiếng Việt (tên hàng, xuất xứ TQ, đơn vị nhập khẩu, HDSD) trước khi lưu thông.
            </div>
          </div>

          <div className="drawer-section" style={{ background: '#fff' }}>
            <div className="drawer-section-title">Biểu phí Sàn TMĐT 2026</div>
            <div style={{ fontSize: 12.5, lineHeight: 1.55, display: 'flex', flexDirection: 'column', gap: 5 }}>
              {compOps.shopeeFee2026 || compOps.tikTokFee2026 || compOps.tiktokFee2026 || compOps.lazadaFee2026 ? (
                <>
                  {compOps.shopeeFee2026 && <div>• <strong>Shopee VN 2026:</strong> {compOps.shopeeFee2026}</div>}
                  {(compOps.tikTokFee2026 || compOps.tiktokFee2026) && <div>• <strong>TikTok Shop 2026:</strong> {compOps.tikTokFee2026 || compOps.tiktokFee2026}</div>}
                  {compOps.lazadaFee2026 && <div>• <strong>Lazada VN 2026:</strong> {compOps.lazadaFee2026}</div>}
                </>
              ) : compOps.platformFeeBreakdown2026 ? (
                <div>{compOps.platformFeeBreakdown2026}</div>
              ) : (
                <>
                  <div>• <strong>Shopee VN:</strong> ~12%–15% (cố định + Freeship Xtra + Voucher Xtra + thanh toán) + <strong>3.000đ phí hạ tầng/đơn</strong>.</div>
                  <div>• <strong>TikTok Shop VN:</strong> ~13%–14.5% (hoa hồng nền tảng + phí giao dịch + SFP) + <strong>3.000đ phí hạ tầng/đơn</strong>.</div>
                  <div>• <strong>Lazada VN:</strong> ~11%–14% tùy ngành hàng &amp; gói Max/Voucher.</div>
                </>
              )}
            </div>
          </div>

          <div className="drawer-section" style={{ background: '#fff' }}>
            <div className="drawer-section-title">Hoàn COD, Đóng gói &amp; Bảo hành MiniService/MiniStamp</div>
            <div style={{ fontSize: 12.5, lineHeight: 1.5, display: 'flex', flexDirection: 'column', gap: 6 }}>
              <div>
                <strong>Tỷ lệ hoàn COD đặc thù:</strong>{' '}
                {compOps.typicalCodReturnBand || compOps.categoryReturnRateNote || `Mặt bằng ngành ${offer.category} dao động 8%–15% (ship hoàn 28.000đ/đơn).`}
              </div>
              <div>
                <strong>Vận hành MiniStamp / MiniService:</strong>{' '}
                {compOps.packagingAndWarrantyNote || compOps.packagingWarrantyOps || 'Dán tem QR MiniStamp kích hoạt bảo hành 30 ngày 1 đổi 1; đồng bộ lệnh đổi trả RO qua MiniService.'}
              </div>
            </div>
          </div>
        </div>
      )}

      {/* ── TAB 5: NCC, Cost-Down & Hành động ────────────────────────────────── */}
      {activeTab === 'supplier' && (
        <>
          <div className="angle-grid-2">
            <div className="drawer-section" style={{ background: '#fff' }}>
              <div className="drawer-section-title">Hồ sơ Uy tín Nhà cung cấp</div>
              <div className="kv-grid">
                <div>
                  <div className="kv-label">Xưởng / Nhà cung cấp</div>
                  <div className="kv-val">{offer.supplierName}</div>
                </div>
                <div>
                  <div className="kv-label">Cụm xưởng / Khu vực</div>
                  <div className="kv-val">{offer.supplierRegion || '—'}</div>
                </div>
                <div>
                  <div className="kv-label">Nền tảng &amp; Huy hiệu</div>
                  <div className="kv-val">{offer.sourcePlatform} · {offer.badgeTier}</div>
                </div>
                <div>
                  <div className="kv-label">Trust ★ / Thâm niên / Quay lại</div>
                  <div className="kv-val mono">
                    {Number(offer.trustScore || 0).toFixed(1)}★ · {offer.yearsInBusiness} năm · {offer.repeatBuyerRatePct}%
                  </div>
                </div>
                <div>
                  <div className="kv-label">MOQ / Giá xưởng</div>
                  <div className="kv-val mono">
                    MOQ {offer.moq} · {offer.factoryPriceCny > 0 ? `${offer.factoryPriceCny}¥ (+${offer.domesticCnShipCny}¥ ship)` : fmtMoney(offer.localWholesaleVnd)}
                  </div>
                </div>
                <div>
                  <div className="kv-label">Cập nhật gần nhất</div>
                  <div className="kv-val mono">{fmtDate(offer.updatedAt)}</div>
                </div>
              </div>
            </div>

            <div className="drawer-section" style={{ background: '#fff' }}>
              <div className="drawer-section-title">Từ khóa CN 1688 &amp; Liên kết Xưởng</div>
              <div className="row" style={{ justifyContent: 'space-between', marginBottom: 10 }}>
                <code className="code-box" style={{ flex: 1 }}>{offer.searchKeywordCn || 'Chưa có từ khóa CN'}</code>
                <button
                  type="button"
                  className="btn ghost xs"
                  onClick={() => onCopyText?.(offer.searchKeywordCn, 'từ khóa 1688')}
                >
                  <Icon name="copy" size={13} />
                  <span>Copy</span>
                </button>
              </div>
              <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
                {safeSourceLink && (
                  <a className="btn ghost xs" href={safeSourceLink} target="_blank" rel="noopener noreferrer">
                    <Icon name="externalLink" size={13} />
                    <span>Mở nguồn 1688 / NCC</span>
                  </a>
                )}
                {safeTikTokLink && (
                  <a className="btn ghost xs" href={safeTikTokLink} target="_blank" rel="noopener noreferrer">
                    <Icon name="externalLink" size={13} />
                    <span>Đối chiếu TikTok VN</span>
                  </a>
                )}
              </div>
            </div>
          </div>

          <div className="drawer-section" style={{ background: '#fff' }}>
            <div className="drawer-section-title">Chiến lược Cost-Down &amp; Ý tưởng Combo B2B</div>
            <div className="angle-grid-2">
              <div>
                <div className="kv-label">Chiến lược Hạ giá vốn (Cost-Down)</div>
                <div style={{ fontSize: 12.8, fontWeight: 500, marginTop: 3, lineHeight: 1.5 }}>
                  {offer.costDownStrategy || 'Đàm phán OEM trắng bỏ hộp màu, ghép lô >500kg đi line chính ngạch.'}
                </div>
              </div>
              <div>
                <div className="kv-label">Ý tưởng Combo / B2B</div>
                <div style={{ fontSize: 12.8, fontWeight: 500, marginTop: 3, lineHeight: 1.5 }}>
                  {offer.comboIdea || 'Ghép 2–3 phụ kiện cùng xưởng thành set giải pháp nâng AOV.'}
                </div>
              </div>
            </div>
            <div className="muted" style={{ fontSize: 12, marginTop: 10, paddingTop: 8, borderTop: '1px solid #f1f5f9' }}>
              <strong>Ghi chú thị trường:</strong> {offer.notes || '—'}
            </div>
          </div>

          <div className="drawer-section" style={{ background: '#fff' }}>
            <div className="drawer-section-title">Chuyển nhanh sang Phân hệ Liên thông</div>
            <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
              <button type="button" className="btn xs" onClick={() => onOpenVideo?.(offer.skuCode)}>
                <Icon name="play" size={13} />
                <span>Tạo Kịch bản &amp; Render Video</span>
              </button>
              <button
                type="button"
                className="btn ghost xs"
                onClick={() => {
                  onClose();
                  onNavigateModule?.('finance-law', 'tax-pnl');
                }}
              >
                <Icon name="calculator" size={13} />
                <span>Tính Thuế 2026 &amp; P&amp;L Lô hàng</span>
              </button>
              <button
                type="button"
                className="btn ghost xs"
                onClick={() => {
                  onClose();
                  onNavigateModule?.('finance-law', 'playbooks');
                }}
              >
                <Icon name="shieldCheck" size={13} />
                <span>Đối chiếu Luật &amp; 35 App</span>
              </button>
              <button
                type="button"
                className="btn ghost xs"
                onClick={() => {
                  onClose();
                  onNavigateModule?.('workflows', 'builder');
                }}
              >
                <Icon name="gitBranch" size={13} />
                <span>Mở Workflow Studio</span>
              </button>
            </div>
          </div>
        </>
      )}
    </DetailDrawer>
  );
}

function getSafeReturnRateLabel(val) {
  const num = Number(val);
  return Number.isFinite(num) && num >= 0 ? `hoàn ${num}%` : 'hoàn 15%';
}
