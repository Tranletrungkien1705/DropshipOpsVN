import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import Icon from '../Icons';
import { api, fmtDate, fmtMoney } from '../../api/client';
import { useVinaPageExport } from '../../vinacore-ui';

const FORMAT_OPTIONS = [
  { id: 'tiktok_review_30s', label: 'TikTok Review 30s' },
  { id: 'before_after_20s', label: 'Before / After 20s' },
  { id: 'compare_trap_30s', label: 'So sánh Bẫy đỏ 30s' },
  { id: 'livestream_60s', label: 'Kịch bản Livestream 60s' }
];

const TONE_OPTIONS = [
  { id: 'honest_deal', label: 'Chân thật & Săn deal' },
  { id: 'expert_review', label: 'Chuyên gia phân tích' },
  { id: 'genz_trend', label: 'Gen Z / Bắt trend' }
];

const ACCENT_SWATCHES = [
  '#14b8a6',
  '#f97316',
  '#ec4899',
  '#6366f1',
  '#eab308',
  '#10b981',
  '#ef4444',
  '#0ea5e9'
];

const RENDER_SPEED_OPTIONS = [
  { id: 'quick', label: 'Nhanh (8 giây — 2s/cảnh)' },
  { id: 'full', label: 'Đủ thời lượng kịch bản (30s–45s)' }
];

const PHASE_BADGE_MAP = {
  hook: { label: 'Hook', cls: 'danger' },
  pain: { label: 'Nỗi đau', cls: 'warning' },
  'nỗi đau': { label: 'Nỗi đau', cls: 'warning' },
  demo: { label: 'Demo', cls: 'primary' },
  proof: { label: 'Bằng chứng', cls: 'info' },
  'bằng chứng': { label: 'Bằng chứng', cls: 'info' },
  cta: { label: 'CTA', cls: 'success' }
};

function getPhaseBadge(phase = '') {
  const key = String(phase).trim().toLowerCase();
  if (PHASE_BADGE_MAP[key]) return PHASE_BADGE_MAP[key];
  if (key.includes('hook')) return PHASE_BADGE_MAP.hook;
  if (key.includes('đau') || key.includes('pain')) return PHASE_BADGE_MAP.pain;
  if (key.includes('demo') || key.includes('unbox')) return PHASE_BADGE_MAP.demo;
  if (key.includes('chứng') || key.includes('proof')) return PHASE_BADGE_MAP.proof;
  if (key.includes('cta') || key.includes('chốt')) return PHASE_BADGE_MAP.cta;
  return { label: phase || 'Phân cảnh', cls: 'secondary' };
}

function hexToRgb(hex = '#14b8a6') {
  const cleaned = String(hex).replace('#', '').trim();
  if (!/^[0-9a-fA-F]{6}$/.test(cleaned)) {
    return { r: 20, g: 184, b: 166 };
  }
  const num = parseInt(cleaned, 16);
  return {
    r: (num >> 16) & 255,
    g: (num >> 8) & 255,
    b: num & 255
  };
}

function rgba(hex, alpha) {
  const { r, g, b } = hexToRgb(hex);
  return `rgba(${r}, ${g}, ${b}, ${alpha})`;
}

function drawRoundedRect(ctx, x, y, w, h, r) {
  const radius = Math.min(r, w / 2, h / 2);
  ctx.beginPath();
  ctx.moveTo(x + radius, y);
  ctx.lineTo(x + w - radius, y);
  ctx.quadraticCurveTo(x + w, y, x + w, y + radius);
  ctx.lineTo(x + w, y + h - radius);
  ctx.quadraticCurveTo(x + w, y + h, x + w - radius, y + h);
  ctx.lineTo(x + radius, y + h);
  ctx.quadraticCurveTo(x, y + h, x, y + h - radius);
  ctx.lineTo(x, y + radius);
  ctx.quadraticCurveTo(x, y, x + radius, y);
  ctx.closePath();
}

function truncateToWidth(ctx, text, maxWidth) {
  const raw = String(text ?? '').trim();
  if (!raw || maxWidth <= 0) return '';
  if (ctx.measureText(raw).width <= maxWidth) return raw;
  const ellipsis = '…';
  if (ctx.measureText(ellipsis).width > maxWidth) return '';
  let lo = 0;
  let hi = raw.length;
  while (lo < hi) {
    const mid = Math.ceil((lo + hi) / 2);
    if (ctx.measureText(`${raw.slice(0, mid)}${ellipsis}`).width <= maxWidth) {
      lo = mid;
    } else {
      hi = mid - 1;
    }
  }
  return `${raw.slice(0, lo)}${ellipsis}`;
}

function wrapTextLines(ctx, text, maxWidth, maxLines = 4) {
  const raw = String(text || '').trim();
  if (!raw) return [];
  const words = raw.split(/\s+/);
  const lines = [];
  let current = '';

  for (let i = 0; i < words.length; i += 1) {
    const candidate = current ? `${current} ${words[i]}` : words[i];
    if (ctx.measureText(candidate).width <= maxWidth) {
      current = candidate;
    } else {
      if (current) lines.push(current);
      current = words[i];
      if (lines.length >= maxLines - 1) {
        const rest = [current, ...words.slice(i + 1)].join(' ');
        let trimmed = rest;
        while (trimmed.length > 3 && ctx.measureText(`${trimmed}...`).width > maxWidth) {
          trimmed = trimmed.slice(0, -1);
        }
        lines.push(trimmed === rest ? rest : `${trimmed}...`);
        return lines;
      }
    }
  }
  if (current) lines.push(current);
  return lines.slice(0, maxLines);
}

function drawCoverImage(ctx, img, x, y, w, h, zoom = 1) {
  const iw = img.naturalWidth || img.width || w;
  const ih = img.naturalHeight || img.height || h;
  if (!iw || !ih) return;

  const baseScale = Math.max(w / iw, h / ih) * zoom;
  const dw = iw * baseScale;
  const dh = ih * baseScale;
  const dx = x + (w - dw) / 2;
  const dy = y + (h - dh) / 2;
  ctx.drawImage(img, dx, dy, dw, dh);
}

function formatSrtTime(totalSeconds) {
  const safe = Math.max(0, Number(totalSeconds) || 0);
  const hours = Math.floor(safe / 3600);
  const mins = Math.floor((safe % 3600) / 60);
  const secs = Math.floor(safe % 60);
  const ms = Math.round((safe - Math.floor(safe)) * 1000);
  const pad = (n, len = 2) => String(n).padStart(len, '0');
  return `${pad(hours)}:${pad(mins)}:${pad(secs)},${pad(ms >= 1000 ? 999 : ms, 3)}`;
}

function buildSrtFromScenes(scenes = [], renderSpeed = 'full') {
  const isQuick = renderSpeed === 'quick';
  return scenes
    .map((sc, idx) => {
      const start = isQuick ? idx * 2 : Number(sc.startSec ?? idx * 5);
      const end = isQuick ? (idx + 1) * 2 : Number(sc.endSec ?? start + 5);
      const caption = String(sc.caption || '').trim();
      const voiceover = String(sc.voiceoverVi || '').trim();
      const headline = String(sc.headline || '').trim();

      const parts = [];
      if (caption) parts.push(caption);
      if (voiceover && voiceover !== caption) {
        parts.push(voiceover);
      }
      if (parts.length === 0 && headline) {
        parts.push(headline);
      }

      const text = parts.join('\n');
      return `${idx + 1}\n${formatSrtTime(start)} --> ${formatSrtTime(end)}\n${text}\n`;
    })
    .join('\n');
}

function pickSupportedMimeType() {
  if (typeof MediaRecorder === 'undefined' || typeof MediaRecorder.isTypeSupported !== 'function') {
    return '';
  }
  const candidates = [
    'video/webm;codecs=vp9,opus',
    'video/webm;codecs=vp8,opus',
    'video/webm;codecs=vp8',
    'video/webm'
  ];
  return candidates.find((type) => MediaRecorder.isTypeSupported(type)) || '';
}

function renderVideoFrame(ctx, payload) {
  const W = 540;
  const H = 960;
  const {
    scene,
    sceneIndex,
    totalScenes,
    sceneProgress = 0.35,
    globalProgress = 0.25,
    offer,
    scriptData,
    imageEntry,
    hashtags = []
  } = payload;

  const accent = scene?.accentHex || '#14b8a6';
  const phaseInfo = getPhaseBadge(scene?.phase);
  const skuLabel = offer?.skuCode || scriptData?.skuCode || 'SKU-HOT';
  const categoryLabel = offer?.category || scriptData?.category || 'TikTok Shop';
  const productName = offer?.productName || scriptData?.productName || 'Sản phẩm xu hướng';
  const salePrice = offer?.targetSalePriceVnd || offer?.marketPriceTikTokVn || 0;
  const landedCost = offer?.activeLandedCostVnd || offer?.landedCostRetailVnd || 0;
  const priceMultiple = offer?.priceMultiple ? `${Number(offer.priceMultiple).toFixed(1)}x` : '';

  ctx.clearRect(0, 0, W, H);

  // 1. Deep dynamic gradient background
  const bgGrad = ctx.createLinearGradient(0, 0, W, H);
  bgGrad.addColorStop(0, '#070b14');
  bgGrad.addColorStop(0.45, rgba(accent, 0.22));
  bgGrad.addColorStop(0.85, '#0b1222');
  bgGrad.addColorStop(1, '#04070e');
  ctx.fillStyle = '#070b14';
  ctx.fillRect(0, 0, W, H);
  ctx.fillStyle = bgGrad;
  ctx.fillRect(0, 0, W, H);

  // Subtle geometric grid
  ctx.save();
  ctx.strokeStyle = 'rgba(255, 255, 255, 0.04)';
  ctx.lineWidth = 1;
  for (let gx = 0; gx <= W; gx += 36) {
    ctx.beginPath();
    ctx.moveTo(gx, 0);
    ctx.lineTo(gx, H);
    ctx.stroke();
  }
  for (let gy = 0; gy <= H; gy += 36) {
    ctx.beginPath();
    ctx.moveTo(0, gy);
    ctx.lineTo(W, gy);
    ctx.stroke();
  }
  ctx.restore();

  // Animated glow particles / orbs
  const orbs = [
    { bx: 110, by: 210, r: 155, phase: 0, alpha: 0.2 },
    { bx: 440, by: 480, r: 185, phase: 1.8, alpha: 0.16 },
    { bx: 150, by: 790, r: 145, phase: 3.1, alpha: 0.14 }
  ];
  orbs.forEach((orb) => {
    const ox = orb.bx + Math.sin(globalProgress * Math.PI * 2 + orb.phase) * 24;
    const oy = orb.by + Math.cos(globalProgress * Math.PI * 2 + orb.phase) * 20;
    const rad = ctx.createRadialGradient(ox, oy, 8, ox, oy, orb.r);
    rad.addColorStop(0, rgba(accent, orb.alpha));
    rad.addColorStop(1, rgba(accent, 0));
    ctx.fillStyle = rad;
    ctx.beginPath();
    ctx.arc(ox, oy, orb.r, 0, Math.PI * 2);
    ctx.fill();
  });

  // 2. Top Stories Progress Bar Segments
  const segCount = Math.max(1, totalScenes);
  const segGap = 6;
  const segMarginX = 24;
  const segTotalW = W - segMarginX * 2 - segGap * (segCount - 1);
  const segW = segTotalW / segCount;
  for (let i = 0; i < segCount; i += 1) {
    const sx = segMarginX + i * (segW + segGap);
    ctx.fillStyle = 'rgba(255, 255, 255, 0.22)';
    drawRoundedRect(ctx, sx, 22, segW, 5, 3);
    ctx.fill();

    let fillRatio = 0;
    if (i < sceneIndex) fillRatio = 1;
    else if (i === sceneIndex) fillRatio = Math.max(0.08, Math.min(1, sceneProgress));

    if (fillRatio > 0) {
      ctx.fillStyle = i === sceneIndex ? accent : '#ffffff';
      drawRoundedRect(ctx, sx, 22, segW * fillRatio, 5, 3);
      ctx.fill();
    }
  }

  // 3. Top Badges Row: SKU + Category + Phase Pill
  ctx.save();
  ctx.font = '700 13px "Be Vietnam Pro", system-ui, sans-serif';

  const phaseRaw = `${phaseInfo.label.toUpperCase()} · ${sceneIndex + 1}/${segCount}`;
  const phaseTxt = truncateToWidth(ctx, phaseRaw, 152);
  const phaseW = ctx.measureText(phaseTxt).width + 24;
  const leftBudget = Math.max(120, W - 48 - phaseW - 16);

  const skuMaxTextW = Math.min(116, Math.floor(leftBudget * 0.42));
  const skuText = truncateToWidth(ctx, skuLabel, skuMaxTextW);
  const skuW = Math.min(140, ctx.measureText(skuText).width + 24);
  ctx.fillStyle = 'rgba(15, 23, 42, 0.85)';
  drawRoundedRect(ctx, 24, 44, skuW, 30, 15);
  ctx.fill();
  ctx.strokeStyle = rgba(accent, 0.7);
  ctx.lineWidth = 1.2;
  ctx.stroke();
  ctx.fillStyle = '#e2e8f0';
  ctx.fillText(skuText, 36, 64);

  const catMaxTextW = Math.max(36, leftBudget - skuW - 22);
  const catShort = truncateToWidth(ctx, categoryLabel, catMaxTextW);
  const catW = Math.min(catMaxTextW + 22, ctx.measureText(catShort).width + 22);
  ctx.fillStyle = 'rgba(255, 255, 255, 0.1)';
  drawRoundedRect(ctx, 24 + skuW + 8, 44, catW, 30, 15);
  ctx.fill();
  ctx.fillStyle = '#cbd5e1';
  ctx.fillText(catShort, 24 + skuW + 19, 64);

  ctx.fillStyle = accent;
  drawRoundedRect(ctx, W - 24 - phaseW, 44, phaseW, 30, 15);
  ctx.fill();
  ctx.fillStyle = '#041014';
  ctx.fillText(phaseTxt, W - 24 - phaseW + 12, 64);
  ctx.restore();

  // 4. Center Visual Stage (540x960 -> card 492x415)
  const stageX = 24;
  const stageY = 96;
  const stageW = W - 48;
  const stageH = 415;

  ctx.save();
  ctx.shadowColor = rgba(accent, 0.32);
  ctx.shadowBlur = 28;
  drawRoundedRect(ctx, stageX, stageY, stageW, stageH, 24);
  ctx.fillStyle = '#0f172a';
  ctx.fill();
  ctx.restore();

  ctx.save();
  drawRoundedRect(ctx, stageX, stageY, stageW, stageH, 24);
  ctx.clip();

  if (imageEntry?.imgElement) {
    const zoom = 1 + 0.08 * sceneProgress;
    drawCoverImage(ctx, imageEntry.imgElement, stageX, stageY, stageW, stageH, zoom);

    const scrim = ctx.createLinearGradient(0, stageY, 0, stageY + stageH);
    scrim.addColorStop(0, 'rgba(6, 10, 20, 0.45)');
    scrim.addColorStop(0.5, 'rgba(6, 10, 20, 0.05)');
    scrim.addColorStop(1, 'rgba(6, 10, 20, 0.82)');
    ctx.fillStyle = scrim;
    ctx.fillRect(stageX, stageY, stageW, stageH);
  } else {
    const cardGrad = ctx.createLinearGradient(stageX, stageY, stageX + stageW, stageY + stageH);
    cardGrad.addColorStop(0, '#0f172a');
    cardGrad.addColorStop(0.55, rgba(accent, 0.24));
    cardGrad.addColorStop(1, '#090e1a');
    ctx.fillStyle = cardGrad;
    ctx.fillRect(stageX, stageY, stageW, stageH);

    const cx = stageX + stageW / 2;
    const cy = stageY + 155;
    for (let ring = 0; ring < 3; ring += 1) {
      const pulse = (sceneProgress + ring * 0.33) % 1;
      const radius = 58 + pulse * 86;
      ctx.beginPath();
      ctx.arc(cx, cy, radius, 0, Math.PI * 2);
      ctx.strokeStyle = rgba(accent, (1 - pulse) * 0.45);
      ctx.lineWidth = 2.5;
      ctx.stroke();
    }

    ctx.fillStyle = rgba(accent, 0.22);
    ctx.beginPath();
    ctx.arc(cx, cy, 56, 0, Math.PI * 2);
    ctx.fill();
    ctx.strokeStyle = accent;
    ctx.lineWidth = 3;
    ctx.stroke();

    ctx.fillStyle = '#ffffff';
    ctx.font = '800 22px "JetBrains Mono", monospace';
    ctx.textAlign = 'center';
    const shortCode = skuLabel.slice(0, 8);
    ctx.fillText(shortCode, cx, cy + 8);
    ctx.textAlign = 'left';

    ctx.font = '700 20px "Be Vietnam Pro", system-ui, sans-serif';
    ctx.fillStyle = '#f8fafc';
    const titleLines = wrapTextLines(ctx, productName, stageW - 56, 2);
    titleLines.forEach((line, li) => {
      ctx.fillText(line, stageX + 28, stageY + 258 + li * 28);
    });

    const barCount = 9;
    const barW = 10;
    const barGap = 8;
    const barsStartX = stageX + stageW - 28 - barCount * (barW + barGap);
    const barsBaseY = stageY + stageH - 26;
    for (let b = 0; b < barCount; b += 1) {
      const wave = Math.abs(Math.sin(globalProgress * Math.PI * 6 + b * 0.75));
      const bh = 10 + wave * 34;
      ctx.fillStyle = b % 2 === 0 ? accent : '#ffffff';
      drawRoundedRect(ctx, barsStartX + b * (barW + barGap), barsBaseY - bh, barW, bh, 4);
      ctx.fill();
    }
  }

  if (scene?.badgeText) {
    ctx.font = '800 14px "Be Vietnam Pro", system-ui, sans-serif';
    const badgeStr = truncateToWidth(ctx, scene.badgeText, stageW - 66);
    if (badgeStr) {
      const bw = Math.min(stageW - 40, ctx.measureText(badgeStr).width + 26);
      ctx.fillStyle = accent;
      drawRoundedRect(ctx, stageX + 18, stageY + 18, bw, 32, 10);
      ctx.fill();
      ctx.fillStyle = '#041014';
      ctx.fillText(badgeStr, stageX + 31, stageY + 39);
    }
  }

  if (salePrice > 0 || landedCost > 0) {
    const priceLabel = salePrice > 0 ? `Giá TikTok: ${fmtMoney(salePrice)}` : 'Kịch bản Demo';
    const costHint =
      landedCost > 0 && priceMultiple
        ? `Vốn ${fmtMoney(landedCost)} · ${priceMultiple}`
        : landedCost > 0
          ? `Giá vốn ${fmtMoney(landedCost)}`
          : '';
    ctx.font = '800 18px "JetBrains Mono", monospace';
    ctx.fillStyle = '#ffffff';
    ctx.fillText(priceLabel, stageX + 24, stageY + stageH - 42);
    if (costHint) {
      ctx.font = '600 13px "Be Vietnam Pro", system-ui, sans-serif';
      ctx.fillStyle = '#a7f3d0';
      ctx.fillText(costHint, stageX + 24, stageY + stageH - 18);
    }
  }

  ctx.restore();

  ctx.save();
  drawRoundedRect(ctx, stageX, stageY, stageW, stageH, 24);
  ctx.strokeStyle = rgba(accent, 0.65);
  ctx.lineWidth = 2;
  ctx.stroke();
  ctx.restore();

  // 5. Bold Wrapped Vietnamese Headline
  ctx.save();
  ctx.font = '800 30px "Be Vietnam Pro", system-ui, sans-serif';
  const headlineLines = wrapTextLines(ctx, scene?.headline || productName, W - 52, 3);
  const headStartY = 556;
  ctx.shadowColor = 'rgba(0, 0, 0, 0.85)';
  ctx.shadowBlur = 12;
  ctx.shadowOffsetY = 3;
  headlineLines.forEach((line, idx) => {
    ctx.fillStyle = idx === 0 ? '#ffffff' : '#f1f5f9';
    ctx.fillText(line, 26, headStartY + idx * 39);
  });

  const barY = headStartY + Math.max(1, headlineLines.length) * 39 - 14;
  ctx.shadowBlur = 0;
  ctx.fillStyle = accent;
  drawRoundedRect(ctx, 26, barY, 72, 5, 3);
  ctx.fill();
  ctx.restore();

  // 6. Bottom TikTok-style Subtitle Lower-Third Box
  const subX = 24;
  const subY = 684;
  const subW = W - 48;
  const subH = 166;
  ctx.save();
  ctx.fillStyle = 'rgba(9, 14, 26, 0.88)';
  drawRoundedRect(ctx, subX, subY, subW, subH, 18);
  ctx.fill();
  ctx.strokeStyle = 'rgba(255, 255, 255, 0.14)';
  ctx.lineWidth = 1.5;
  ctx.stroke();

  ctx.fillStyle = accent;
  drawRoundedRect(ctx, subX + 14, subY + 18, 5, subH - 36, 3);
  ctx.fill();

  ctx.font = '700 15px "Be Vietnam Pro", system-ui, sans-serif';
  ctx.fillStyle = accent;
  const captionStr = scene?.caption || `Cảnh ${sceneIndex + 1} · ${phaseInfo.label}`;
  const capLines = wrapTextLines(ctx, captionStr, subW - 44, 1);
  ctx.fillText(capLines[0] || '', subX + 30, subY + 38);

  ctx.font = '600 18px "Be Vietnam Pro", system-ui, sans-serif';
  ctx.fillStyle = '#f8fafc';
  const voLines = wrapTextLines(ctx, scene?.voiceoverVi || scene?.caption || '', subW - 44, 4);
  voLines.forEach((line, idx) => {
    ctx.fillText(line, subX + 30, subY + 68 + idx * 25);
  });
  ctx.restore();

  // 7. Bottom CTA Bar & Hashtags
  const ctaY = 868;
  ctx.save();
  const ctaGrad = ctx.createLinearGradient(24, ctaY, W - 24, ctaY + 46);
  ctaGrad.addColorStop(0, accent);
  ctaGrad.addColorStop(1, '#0f766e');
  ctx.fillStyle = ctaGrad;
  drawRoundedRect(ctx, 24, ctaY, W - 48, 44, 14);
  ctx.fill();

  ctx.font = '700 15px "Be Vietnam Pro", system-ui, sans-serif';
  ctx.fillStyle = '#ffffff';
  const ctaText = scene?.visualCue
    ? `${scene.visualCue}`
    : 'Nhấn giỏ hàng góc trái để săn giá xưởng ngay!';
  const ctaLines = wrapTextLines(ctx, ctaText, W - 80, 1);
  ctx.fillText(ctaLines[0] || ctaText, 40, ctaY + 27);

  ctx.font = '500 12.5px "JetBrains Mono", monospace';
  ctx.fillStyle = '#94a3b8';
  const hashLine = (hashtags && hashtags.length > 0 ? hashtags : ['#tiktokshop', '#review', '#sandeal']).slice(0, 4).join(' ');
  const hashWrapped = wrapTextLines(ctx, hashLine, W - 48, 1);
  ctx.fillText(hashWrapped[0] || '', 26, 938);
  ctx.restore();
}

export default function VideoRenderStudioView({
  offers = [],
  initialSkuCode = '',
  cnyRate = 3550,
  mode = 'retail',
  channel = 'tiktok_affiliate',
  isAuthenticated = false,
  notify
}) {
  const [skuSearch, setSkuSearch] = useState('');
  const [selectedSkuCode, setSelectedSkuCode] = useState(initialSkuCode || '');
  const [format, setFormat] = useState('tiktok_review_30s');
  const [tone, setTone] = useState('honest_deal');
  const [customHook, setCustomHook] = useState('');

  const [loadingScript, setLoadingScript] = useState(false);
  const [scriptError, setScriptError] = useState('');
  const [scriptData, setScriptData] = useState(null);
  const [editableScenes, setEditableScenes] = useState([]);

  const [uploadedImages, setUploadedImages] = useState([]);
  const [sceneImageMap, setSceneImageMap] = useState({});
  const objectUrlsRef = useRef([]);

  const canvasRef = useRef(null);
  const [activeSceneIdx, setActiveSceneIdx] = useState(0);
  const [previewPlaying, setPreviewPlaying] = useState(false);
  const [renderSpeed, setRenderSpeed] = useState('quick');
  const [includeAudio, setIncludeAudio] = useState(true);
  const [isRendering, setIsRendering] = useState(false);
  const [renderProgress, setRenderProgress] = useState(0);
  const [renderStatus, setRenderStatus] = useState('');
  const [videoResult, setVideoResult] = useState(null);
  const [dockerOpen, setDockerOpen] = useState(false);

  const [renderedGallery, setRenderedGallery] = useState([]);
  const [loadingGallery, setLoadingGallery] = useState(false);
  const [uploadingVideo, setUploadingVideo] = useState(false);
  const [deletingVideoId, setDeletingVideoId] = useState(null);

  const loadRenderedGallery = useCallback(async () => {
    setLoadingGallery(true);
    try {
      const res = await api.getRenderedVideos();
      if (!mountedRef.current) return;
      setRenderedGallery(Array.isArray(res?.items) ? res.items : []);
    } catch (err) { console.warn('[VinaCore]', err?.message || err); } finally {
      if (mountedRef.current) setLoadingGallery(false);
    }
  }, []);

  useEffect(() => {
    loadRenderedGallery();
  }, [loadRenderedGallery]);

  async function handleDeleteGalleryVideo(video) {
    if (!video?.id || deletingVideoId) return;
    setDeletingVideoId(video.id);
    try {
      await api.deleteRenderedVideo(video.id);
      setRenderedGallery((prev) => prev.filter((item) => item.id !== video.id));
      emitNotify(`Đã xóa video ${video.videoCode} khỏi thư viện.`, 'ok');
    } catch (err) {
      emitNotify(err?.message || 'Không thể xóa video.', 'err');
    } finally {
      if (mountedRef.current) setDeletingVideoId(null);
    }
  }

  const mountedRef = useRef(true);
  const autoGeneratedRef = useRef(false);
  const lastInitialSkuRef = useRef(initialSkuCode);
  const rafRef = useRef(null);
  const previewRafRef = useRef(null);
  const recorderRef = useRef(null);
  const streamRef = useRef(null);
  const audioCtxRef = useRef(null);
  const audioTimerRef = useRef(null);
  const videoUrlRef = useRef(null);
  const renderCancelledRef = useRef(false);
  const fileInputRef = useRef(null);

  function emitNotify(message, type = 'ok') {
    if (typeof notify === 'function') {
      notify(message, type);
    }
  }

  function revokeAllUploadedUrls() {
    objectUrlsRef.current.forEach((url) => {
      try {
        URL.revokeObjectURL(url);
      } catch (err) { console.warn('[VinaCore]', err?.message || err); }
    });
    objectUrlsRef.current = [];
  }

  function stopActiveRenderCleanup() {
    if (rafRef.current) {
      cancelAnimationFrame(rafRef.current);
      rafRef.current = null;
    }
    if (audioTimerRef.current) {
      clearInterval(audioTimerRef.current);
      audioTimerRef.current = null;
    }
    if (audioCtxRef.current) {
      try {
        audioCtxRef.current.close();
      } catch (err) { console.warn('[VinaCore]', err?.message || err); }
      audioCtxRef.current = null;
    }
    if (streamRef.current) {
      try {
        streamRef.current.getTracks().forEach((t) => t.stop());
      } catch (err) { console.warn('[VinaCore]', err?.message || err); }
      streamRef.current = null;
    }
    if (recorderRef.current) {
      recorderRef.current.onstop = null;
      recorderRef.current.onerror = null;
      recorderRef.current.ondataavailable = null;
      if (recorderRef.current.state !== 'inactive') {
        try {
          recorderRef.current.stop();
        } catch (err) { console.warn('[VinaCore]', err?.message || err); }
      }
      recorderRef.current = null;
    }
  }

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
      renderCancelledRef.current = true;
      stopActiveRenderCleanup();
      revokeAllUploadedUrls();
      if (previewRafRef.current) {
        cancelAnimationFrame(previewRafRef.current);
        previewRafRef.current = null;
      }
      if (videoUrlRef.current) {
        try {
          URL.revokeObjectURL(videoUrlRef.current);
        } catch (err) { console.warn('[VinaCore]', err?.message || err); }
        videoUrlRef.current = null;
      }
    };
  }, []);

  const filteredOffers = useMemo(() => {
    const q = skuSearch.trim().toLowerCase();
    if (!q) return offers;
    return offers.filter((o) =>
      [o.skuCode, o.productName, o.category, o.subNiche]
        .filter(Boolean)
        .some((field) => String(field).toLowerCase().includes(q))
    );
  }, [offers, skuSearch]);

  const selectedOffer = useMemo(
    () => offers.find((o) => o.skuCode === selectedSkuCode) || offers[0] || null,
    [offers, selectedSkuCode]
  );

  useVinaPageExport(() => {
    const skuLabel = selectedOffer?.skuCode || selectedSkuCode || 'SKU';
    const buildPayload = () => ({
      title: `Kịch bản & Storyboard Video 9:16 — ${skuLabel}`,
      subtitle: `${selectedOffer?.productName || ''} · Định dạng: ${format} · Tone: ${tone}`,
      fileName: `DropshipOpsVN-Video-Script-${skuLabel}`,
      columns: ['Cảnh', 'Giai đoạn', 'Tiêu đề', 'Caption trên video', 'Lời thoại Voiceover (VN)', 'Visual Cue / CTA'],
      rows: (editableScenes || []).map((sc, idx) => [
        `#${sc.index ?? idx + 1}`,
        sc.phase || 'Scene',
        sc.headline || '—',
        sc.caption || '—',
        sc.voiceoverVi || '—',
        sc.visualCue || '—'
      ])
    });
    return {
      title: `Kịch bản Video 9:16 (${skuLabel})`,
      onExportExcel: () => api.export.tableXlsx(buildPayload(), `DropshipOpsVN-Video-${skuLabel}.xlsx`),
      onExportPdf: () => api.export.tablePdf(buildPayload(), `DropshipOpsVN-Video-${skuLabel}.pdf`)
    };
  }, [selectedOffer?.skuCode, selectedOffer?.productName, selectedSkuCode, format, tone, editableScenes]);

  async function handleGenerateScript(overrideSku) {
    if (!isAuthenticated) {
      emitNotify('Vui lòng đăng nhập MiniSSO để tạo kịch bản video AI.', 'err');
      return;
    }
    const targetSku = overrideSku || selectedSkuCode || offers[0]?.skuCode;
    if (!targetSku) {
      emitNotify('Chưa có SKU nào để sinh kịch bản.', 'err');
      return;
    }
    setLoadingScript(true);
    setScriptError('');
    try {
      const res = await api.generateVideoScript({
        skuCode: targetSku,
        format,
        tone,
        customHook: customHook.trim(),
        cnyRate,
        mode,
        channel
      });
      if (!mountedRef.current) return;
      setScriptData(res);
      const scenes = Array.isArray(res?.scenes)
        ? res.scenes.map((sc, idx) => ({
            ...sc,
            index: sc.index ?? idx + 1,
            accentHex: sc.accentHex || ACCENT_SWATCHES[idx % ACCENT_SWATCHES.length]
          }))
        : [];
      setEditableScenes(scenes);
      setActiveSceneIdx(0);
    } catch (err) {
      if (!mountedRef.current) return;
      const msg = err?.message || 'Không sinh được kịch bản video từ SKU.';
      setScriptError(msg);
      emitNotify(msg, 'err');
    } finally {
      if (!mountedRef.current) return;
      setLoadingScript(false);
    }
  }

  useEffect(() => {
    if (!offers || offers.length === 0) return;

    const incomingChanged = initialSkuCode && initialSkuCode !== lastInitialSkuRef.current;
    if (incomingChanged) {
      lastInitialSkuRef.current = initialSkuCode;
      const exists = offers.some((o) => o.skuCode === initialSkuCode);
      const nextSku = exists ? initialSkuCode : offers[0].skuCode;
      setSelectedSkuCode(nextSku);
      if (isAuthenticated) {
        autoGeneratedRef.current = true;
        handleGenerateScript(nextSku);
      }
      return;
    }

    if (!selectedSkuCode) {
      const firstSku =
        initialSkuCode && offers.some((o) => o.skuCode === initialSkuCode)
          ? initialSkuCode
          : offers[0].skuCode;
      setSelectedSkuCode(firstSku);
      if (isAuthenticated && !autoGeneratedRef.current) {
        autoGeneratedRef.current = true;
        handleGenerateScript(firstSku);
      }
      return;
    }

    if (isAuthenticated && !autoGeneratedRef.current) {
      autoGeneratedRef.current = true;
      handleGenerateScript(selectedSkuCode);
    }
  }, [offers, initialSkuCode, isAuthenticated]);

  function getImageForScene(sceneIndex) {
    if (!uploadedImages.length) return null;
    const mappedId = sceneImageMap[sceneIndex];
    if (mappedId) {
      const found = uploadedImages.find((img) => img.id === mappedId);
      if (found) return found;
    }
    return uploadedImages[sceneIndex % uploadedImages.length];
  }

  useEffect(() => {
    if (isRendering || previewPlaying) return;
    const canvas = canvasRef.current;
    if (!canvas) return;
    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    const total = editableScenes.length || 1;
    const safeIdx = Math.min(activeSceneIdx, total - 1);
    const currentScene = editableScenes[safeIdx] || {
      index: 1,
      phase: 'Hook',
      headline: selectedOffer?.productName || 'Chọn SKU để sinh kịch bản',
      caption: 'Kéo thả ảnh hoặc chỉnh sửa trực tiếp từng phân cảnh',
      voiceoverVi: 'Studio render video dọc 9:16 chạy 100% trên trình duyệt.',
      badgeText: selectedOffer?.verdict || 'SẴN SÀNG',
      accentHex: '#14b8a6'
    };

    renderVideoFrame(ctx, {
      scene: currentScene,
      sceneIndex: safeIdx,
      totalScenes: total,
      sceneProgress: 0.45,
      globalProgress: (safeIdx + 0.45) / total,
      offer: selectedOffer,
      scriptData,
      imageEntry: getImageForScene(safeIdx),
      hashtags: scriptData?.hashtags || []
    });
  }, [
    editableScenes,
    activeSceneIdx,
    uploadedImages,
    sceneImageMap,
    selectedOffer,
    scriptData,
    isRendering,
    previewPlaying
  ]);

  useEffect(() => {
    if (!previewPlaying || isRendering || editableScenes.length === 0) {
      if (previewRafRef.current) {
        cancelAnimationFrame(previewRafRef.current);
        previewRafRef.current = null;
      }
      return;
    }

    const canvas = canvasRef.current;
    const ctx = canvas?.getContext('2d');
    if (!canvas || !ctx) return;

    const sceneDur = 2.2;
    const totalDur = editableScenes.length * sceneDur;
    const startTs = performance.now();

    const tick = (now) => {
      const elapsed = ((now - startTs) / 1000) % totalDur;
      const idx = Math.min(editableScenes.length - 1, Math.floor(elapsed / sceneDur));
      const localProgress = (elapsed - idx * sceneDur) / sceneDur;
      const globalProgress = elapsed / totalDur;

      renderVideoFrame(ctx, {
        scene: editableScenes[idx],
        sceneIndex: idx,
        totalScenes: editableScenes.length,
        sceneProgress: localProgress,
        globalProgress,
        offer: selectedOffer,
        scriptData,
        imageEntry: getImageForScene(idx),
        hashtags: scriptData?.hashtags || []
      });

      previewRafRef.current = requestAnimationFrame(tick);
    };

    previewRafRef.current = requestAnimationFrame(tick);
    return () => {
      if (previewRafRef.current) {
        cancelAnimationFrame(previewRafRef.current);
        previewRafRef.current = null;
      }
    };
  }, [previewPlaying, isRendering, editableScenes, uploadedImages, sceneImageMap, selectedOffer, scriptData]);

  function handleUploadImages(e) {
    const files = Array.from(e.target.files || []).filter((f) => f.type.startsWith('image/'));
    if (files.length === 0) return;

    revokeAllUploadedUrls();
    setSceneImageMap({});

    const nextEntries = files.map((file, idx) => {
      const url = URL.createObjectURL(file);
      objectUrlsRef.current.push(url);
      const entry = {
        id: `img-${Date.now()}-${idx}`,
        name: file.name,
        url,
        imgElement: null
      };
      const img = new Image();
      img.onload = () => {
        if (!mountedRef.current) return;
        setUploadedImages((prev) =>
          prev.map((item) => (item.id === entry.id ? { ...item, imgElement: img } : item))
        );
      };
      img.src = url;
      return entry;
    });

    setUploadedImages(nextEntries);
    emitNotify(`Đã nạp ${nextEntries.length} ảnh sản phẩm vào Studio.`, 'ok');
    if (fileInputRef.current) fileInputRef.current.value = '';
  }

  function handleClearImages() {
    revokeAllUploadedUrls();
    setUploadedImages([]);
    setSceneImageMap({});
    if (fileInputRef.current) fileInputRef.current.value = '';
    emitNotify('Đã xóa toàn bộ ảnh sản phẩm đính kèm.', 'ok');
  }

  function updateSceneField(idx, field, value) {
    setEditableScenes((prev) =>
      prev.map((sc, i) => (i === idx ? { ...sc, [field]: value } : sc))
    );
  }

  function handleCancelRender() {
    if (!isRendering) return;
    renderCancelledRef.current = true;
    stopActiveRenderCleanup();
    setIsRendering(false);
    setRenderProgress(0);
    setRenderStatus('Đã dừng render theo yêu cầu.');
    emitNotify('Đã dừng quá trình render video.', 'ok');
  }

  function handleStartRender() {
    if (isRendering) return;
    if (!editableScenes.length) {
      emitNotify('Vui lòng sinh kịch bản trước khi render video.', 'err');
      return;
    }

    const canvas = canvasRef.current;
    if (!canvas || typeof canvas.captureStream !== 'function' || typeof MediaRecorder === 'undefined') {
      emitNotify('Trình duyệt hiện tại chưa hỗ trợ Canvas MediaRecorder để xuất .webm.', 'err');
      return;
    }

    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    setPreviewPlaying(false);
    renderCancelledRef.current = false;
    setIsRendering(true);
    setRenderProgress(0);
    setRenderStatus('Đang khởi tạo luồng render 540×960 @ 30fps...');

    const totalScenes = editableScenes.length;
    const isQuick = renderSpeed === 'quick';
    const sceneIntervals = editableScenes.map((sc, idx) => {
      if (isQuick) {
        const slice = 2;
        return {
          start: idx * slice,
          end: (idx + 1) * slice
        };
      }
      const start = Number(sc.startSec);
      const end = Number(sc.endSec);
      if (Number.isFinite(start) && Number.isFinite(end) && end > start) {
        return { start, end };
      }
      const fallbackDur = Number(scriptData?.totalDurationSec) || totalScenes * 6;
      const slice = fallbackDur / totalScenes;
      return { start: idx * slice, end: (idx + 1) * slice };
    });

    const totalDurationSec = sceneIntervals[sceneIntervals.length - 1]?.end || 8;

    let canvasStream;
    try {
      canvasStream = canvas.captureStream(30);
    } catch (err) {
      setIsRendering(false);
      setRenderStatus('');
      emitNotify(`Không tạo được captureStream: ${err?.message || 'Lỗi trình duyệt'}`, 'err');
      return;
    }

    const tracks = [...canvasStream.getVideoTracks()];

    if (includeAudio) {
      try {
        const AudioCtx = window.AudioContext || window.webkitAudioContext;
        if (AudioCtx) {
          const audioCtx = new AudioCtx();
          if (audioCtx.state === 'suspended') {
            audioCtx.resume().catch(() => {});
          }
          const dest = audioCtx.createMediaStreamDestination();
          const masterGain = audioCtx.createGain();
          masterGain.gain.value = 0.08;
          masterGain.connect(dest);

          const notes = [261.63, 329.63, 392.0, 523.25];
          let step = 0;

          const playPulse = () => {
            try {
              const now = audioCtx.currentTime;
              const osc = audioCtx.createOscillator();
              const env = audioCtx.createGain();
              osc.type = 'triangle';
              osc.frequency.setValueAtTime(notes[step % notes.length], now);
              env.gain.setValueAtTime(0.001, now);
              env.gain.exponentialRampToValueAtTime(0.35, now + 0.03);
              env.gain.exponentialRampToValueAtTime(0.001, now + 0.24);
              osc.connect(env);
              env.connect(masterGain);
              osc.start(now);
              osc.stop(now + 0.26);
              step += 1;
            } catch (err) { console.warn('[VinaCore]', err?.message || err); }
          };

          playPulse();
          audioTimerRef.current = setInterval(playPulse, 480);
          audioCtxRef.current = audioCtx;
          dest.stream.getAudioTracks().forEach((t) => tracks.push(t));
        }
      } catch (err) { console.warn('[VinaCore]', err?.message || err); }
    }

    const combinedStream = new MediaStream(tracks);
    streamRef.current = combinedStream;

    const chosenMime = pickSupportedMimeType();
    let recorder;
    try {
      recorder = chosenMime
        ? new MediaRecorder(combinedStream, { mimeType: chosenMime, videoBitsPerSecond: 2400000 })
        : new MediaRecorder(combinedStream);
    } catch {
      try {
        recorder = new MediaRecorder(combinedStream);
      } catch (err2) {
        stopActiveRenderCleanup();
        setIsRendering(false);
        setRenderStatus('');
        emitNotify(`Không khởi tạo được MediaRecorder: ${err2?.message || 'Không hỗ trợ'}`, 'err');
        return;
      }
    }

    recorderRef.current = recorder;
    const chunks = [];

    recorder.ondataavailable = (ev) => {
      if (ev.data && ev.data.size > 0) {
        chunks.push(ev.data);
      }
    };

    recorder.onerror = () => {
      if (!mountedRef.current || renderCancelledRef.current) {
        stopActiveRenderCleanup();
        return;
      }
      stopActiveRenderCleanup();
      setIsRendering(false);
      setRenderStatus('MediaRecorder gặp lỗi khi ghi khung hình.');
      emitNotify('Render video thất bại do lỗi MediaRecorder.', 'err');
    };

    recorder.onstop = () => {
      if (!mountedRef.current || renderCancelledRef.current) {
        stopActiveRenderCleanup();
        return;
      }
      stopActiveRenderCleanup();
      setIsRendering(false);

      if (chunks.length === 0) {
        setRenderStatus('Không thu được dữ liệu video.');
        emitNotify('File video đầu ra rỗng.', 'err');
        return;
      }

      const finalMime = recorder.mimeType || chosenMime || 'video/webm';
      const blob = new Blob(chunks, { type: finalMime });

      if (videoUrlRef.current) {
        try {
          URL.revokeObjectURL(videoUrlRef.current);
        } catch (err) { console.warn('[VinaCore]', err?.message || err); }
      }
      const nextUrl = URL.createObjectURL(blob);
      videoUrlRef.current = nextUrl;

      const durRounded = Math.round(totalDurationSec * 10) / 10;
      setVideoResult({
        url: nextUrl,
        sizeKb: Math.max(1, Math.round(blob.size / 1024)),
        mimeType: finalMime,
        durationSec: durRounded
      });
      setRenderProgress(100);
      setRenderStatus('Hoàn tất! Đang lưu video .webm vào Thư viện máy chủ...');
      emitNotify('Render video .webm thành công! Đang lưu vào Thư viện...', 'ok');

      // Tự động upload & lưu bền vững lên DB + đĩa wwwroot/media/videos
      const skuForUpload = selectedOffer?.skuCode || scriptData?.skuCode || 'STUDIO-9X16';
      const prodForUpload = selectedOffer?.productName || scriptData?.productName || skuForUpload;
      const titleForUpload = scriptData?.title || `Video 9:16 — ${prodForUpload}`;
      const summaryForUpload = editableScenes
        .map((sc, idx) => `Cảnh ${idx + 1}: ${sc.headline || sc.caption || ''}`)
        .filter(Boolean)
        .join(' · ')
        .slice(0, 900);

      const formData = new FormData();
      formData.append('file', blob, `${skuForUpload.toLowerCase()}-9x16.webm`);
      formData.append('skuCode', skuForUpload);
      formData.append('productName', prodForUpload);
      formData.append('title', titleForUpload);
      formData.append('format', `9:16 (${renderSpeed === 'quick' ? 'Nhanh 8s' : 'Đủ kịch bản'})`);
      formData.append('durationSec', String(durRounded));
      formData.append('mimeType', finalMime);
      formData.append('scriptSummary', summaryForUpload);
      formData.append('createdBy', 'Video Studio 9:16');

      setUploadingVideo(true);
      api.uploadRenderedVideo(formData)
        .then((saved) => {
          if (!mountedRef.current || !saved) return;
          setRenderedGallery((prev) => [saved, ...prev.filter((item) => item.id !== saved.id)]);
          setVideoResult((prev) => prev ? { ...prev, persistedUrl: saved.videoUrl, videoCode: saved.videoCode } : prev);
          setRenderStatus(`Đã lưu bền vững vào Thư viện (${saved.videoCode}) — sẵn sàng phát lại & tải xuống!`);
          emitNotify(`Đã lưu video ${saved.videoCode} vào Thư viện .webm!`, 'ok');
        })
        .catch((err) => {
          if (!mountedRef.current) return;
          setRenderStatus('Video .webm đã xuất cục bộ (chưa đồng bộ được lên thư viện máy chủ).');
          emitNotify(err?.message || 'Chưa lưu được video lên máy chủ.', 'err');
        })
        .finally(() => {
          if (mountedRef.current) setUploadingVideo(false);
        });
    };

    renderVideoFrame(ctx, {
      scene: editableScenes[0],
      sceneIndex: 0,
      totalScenes,
      sceneProgress: 0,
      globalProgress: 0,
      offer: selectedOffer,
      scriptData,
      imageEntry: getImageForScene(0),
      hashtags: scriptData?.hashtags || []
    });

    recorder.start(250);
    const startWallMs = performance.now();

    const stepFrame = (nowMs) => {
      if (!mountedRef.current || renderCancelledRef.current) return;

      const elapsedSec = (nowMs - startWallMs) / 1000;
      const clampedSec = Math.min(totalDurationSec, elapsedSec);

      let sIdx = totalScenes - 1;
      for (let i = 0; i < sceneIntervals.length; i += 1) {
        if (clampedSec < sceneIntervals[i].end) {
          sIdx = i;
          break;
        }
      }
      const interval = sceneIntervals[sIdx];
      const span = Math.max(0.1, interval.end - interval.start);
      const localProgress = Math.max(0, Math.min(1, (clampedSec - interval.start) / span));
      const globalProgress = Math.max(0, Math.min(1, clampedSec / totalDurationSec));

      renderVideoFrame(ctx, {
        scene: editableScenes[sIdx],
        sceneIndex: sIdx,
        totalScenes,
        sceneProgress: localProgress,
        globalProgress,
        offer: selectedOffer,
        scriptData,
        imageEntry: getImageForScene(sIdx),
        hashtags: scriptData?.hashtags || []
      });

      const pct = Math.min(99, Math.round(globalProgress * 100));
      setRenderProgress(pct);
      setRenderStatus(
        `Đang render Cảnh ${sIdx + 1}/${totalScenes} (${clampedSec.toFixed(1)}s / ${totalDurationSec.toFixed(1)}s)...`
      );

      if (elapsedSec >= totalDurationSec) {
        if (recorderRef.current && recorderRef.current.state === 'recording') {
          recorderRef.current.stop();
        }
        return;
      }

      rafRef.current = requestAnimationFrame(stepFrame);
    };

    rafRef.current = requestAnimationFrame(stepFrame);
  }

  function triggerBlobDownload(content, mime, filename) {
    const blob = new Blob([content], { type: mime });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = filename;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }

  function handleDownloadSrt() {
    const content = editableScenes.length
      ? buildSrtFromScenes(editableScenes, renderSpeed)
      : scriptData?.srtContent || '';
    if (!content) {
      emitNotify('Chưa có phụ đề .srt để tải xuống.', 'err');
      return;
    }
    const slug = (selectedOffer?.skuCode || scriptData?.skuCode || 'video-script').toLowerCase();
    triggerBlobDownload(content, 'text/plain;charset=utf-8', `${slug}-subtitles.srt`);
    emitNotify('Đã tải file phụ đề .srt theo phân cảnh hiện tại.', 'ok');
  }

  async function handleCopyText(text, successMsg) {
    if (!text) return;
    try {
      await navigator.clipboard.writeText(text);
      emitNotify(successMsg, 'ok');
    } catch {
      emitNotify('Trình duyệt không cho phép copy tự động.', 'err');
    }
  }

  function handleDownloadDockerScript() {
    const scriptText = scriptData?.dockerPipelineScript || '';
    if (!scriptText) return;
    const slug = (selectedOffer?.skuCode || scriptData?.skuCode || 'render').toLowerCase();
    triggerBlobDownload(scriptText, 'text/x-shellscript;charset=utf-8', `${slug}-ffmpeg-batch.sh`);
    emitNotify('Đã tải Docker + FFmpeg batch script (.sh).', 'ok');
  }

  const hashtagsText = (scriptData?.hashtags || []).join(' ');

  return (
    <div>
      <div className="view-header">
        <div>
          <h2 className="view-title">
            <Icon name="play" size={20} />
            <span>Studio Kịch bản &amp; Render Video 9:16</span>
            <span className="badge success">100% Client-Side</span>
          </h2>
          <p className="view-subtitle">
            Sinh kịch bản bán hàng theo SKU, chỉnh sửa phân cảnh trực tiếp và render video dọc 540×960 (.webm) ngay trên trình duyệt.
          </p>
        </div>
        <div className="row">
          {scriptData?.musicStyle && (
            <span className="pill">
              <Icon name="zap" size={12} />
              Nhạc gợi ý: {scriptData.musicStyle}
            </span>
          )}
          {scriptData?.totalDurationSec > 0 && (
            <span className="badge primary mono">
              {scriptData.totalDurationSec}s · {editableScenes.length} cảnh
            </span>
          )}
        </div>
      </div>

      {/* THƯ VIỆN VIDEO .WEBM ĐÃ RENDER (BỀN VỮNG TRÊN DB & ĐĨA) */}
      <div className="card" style={{ marginBottom: 16 }}>
        <div className="card-header" style={{ flexWrap: 'wrap', gap: 10 }}>
          <div>
            <h3 className="card-title" style={{ marginBottom: 2 }}>
              <Icon name="play" size={16} />
              <span>Thư viện Video .webm đã render ({renderedGallery.length})</span>
              {uploadingVideo && <span className="badge info">Đang lưu video mới...</span>}
            </h3>
            <div className="muted" style={{ fontSize: 12 }}>
              Lưu trữ bền vững trên máy chủ — phát trực tiếp trên trình duyệt, tải tệp .webm gốc hoặc render thêm từ Studio bên dưới.
            </div>
          </div>
          <button
            type="button"
            className="btn ghost xs"
            disabled={loadingGallery}
            onClick={loadRenderedGallery}
          >
            <Icon name="refresh" size={13} />
            <span>{loadingGallery ? 'Đang tải...' : 'Làm mới thư viện'}</span>
          </button>
        </div>

        {renderedGallery.length === 0 ? (
          <div className="center muted" style={{ padding: '20px 12px' }}>
            {loadingGallery ? 'Đang tải thư viện video .webm...' : 'Chưa có video .webm nào trong thư viện. Nhấn "Render Video .webm ngay" để tạo video đầu tiên.'}
          </div>
        ) : (
          <div
            style={{
              display: 'grid',
              gridTemplateColumns: 'repeat(auto-fill, minmax(310px, 1fr))',
              gap: 14
            }}
          >
            {renderedGallery.map((vid) => {
              const sizeMb = (Number(vid.fileSizeBytes || 0) / (1024 * 1024)).toFixed(2);
              const sizeLabel = Number(vid.fileSizeBytes || 0) >= 1024 * 1024
                ? `${sizeMb} MB`
                : `${Math.max(1, Math.round(Number(vid.fileSizeBytes || 0) / 1024))} KB`;
              return (
                <div
                  key={vid.id || vid.videoCode}
                  style={{
                    border: '1px solid var(--border)',
                    borderRadius: 12,
                    overflow: 'hidden',
                    background: '#ffffff',
                    display: 'flex',
                    flexDirection: 'column',
                    boxShadow: '0 4px 12px rgba(15, 23, 42, 0.05)'
                  }}
                >
                  <div
                    style={{
                      background: '#070b14',
                      display: 'flex',
                      justifyContent: 'center',
                      alignItems: 'center',
                      padding: 8
                    }}
                  >
                    <video
                      controls
                      playsInline
                      preload="metadata"
                      src={vid.videoUrl}
                      style={{
                        width: '100%',
                        maxHeight: 280,
                        borderRadius: 8,
                        background: '#000000',
                        objectFit: 'contain'
                      }}
                    />
                  </div>
                  <div style={{ padding: 12, display: 'flex', flexDirection: 'column', gap: 8, flex: 1 }}>
                    <div className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
                      <span className="badge primary mono">{vid.videoCode}</span>
                      {vid.skuCode && <span className="badge info mono">{vid.skuCode}</span>}
                      <span className="badge secondary">{vid.format || '9:16'}</span>
                      <span className="badge success mono">{vid.durationSec ? `${vid.durationSec}s` : 'WebM'} · {sizeLabel}</span>
                    </div>
                    <div style={{ fontWeight: 700, fontSize: 13.5, color: '#0f172a', lineHeight: 1.35 }}>
                      {vid.title}
                    </div>
                    {vid.scriptSummary && (
                      <div className="muted" style={{ fontSize: 12, lineHeight: 1.4 }}>
                        {vid.scriptSummary}
                      </div>
                    )}
                    <div className="muted" style={{ fontSize: 11.2, marginTop: 'auto' }}>
                      Nguồn: {vid.createdBy || 'Video Studio'} · {fmtDate(vid.createdAtUtc)}
                    </div>
                    <div className="row" style={{ gap: 8, marginTop: 4 }}>
                      <a
                        href={vid.videoUrl}
                        download={`${(vid.videoCode || 'video').toLowerCase()}.webm`}
                        className="btn sm"
                        style={{ flex: 1, justifyContent: 'center' }}
                      >
                        <Icon name="download" size={13} />
                        <span>Tải .webm</span>
                      </a>
                      <button
                        type="button"
                        className="btn danger-ghost sm"
                        disabled={deletingVideoId === vid.id}
                        onClick={() => handleDeleteGalleryVideo(vid)}
                        title="Xóa video khỏi thư viện"
                      >
                        <Icon name="trash" size={13} />
                        <span>{deletingVideoId === vid.id ? 'Đang xóa...' : 'Xóa'}</span>
                      </button>
                    </div>
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </div>

      <div className="dash-grid-2" style={{ alignItems: 'start' }}>
        {/* LEFT PANEL: Script Generator, Product Photos & Editable Scenes */}
        <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
          {/* 1. Script Generator Configuration */}
          <div className="card" style={{ marginBottom: 0 }}>
            <div className="card-header">
              <h3 className="card-title">
                <Icon name="sliders" size={16} />
                <span>1. Cấu hình sinh kịch bản</span>
              </h3>
              <button
                type="button"
                className="btn sm"
                disabled={loadingScript || offers.length === 0}
                onClick={() => handleGenerateScript()}
              >
                <Icon name="refresh" size={14} />
                <span>{loadingScript ? 'Đang sinh...' : 'Sinh kịch bản từ SKU'}</span>
              </button>
            </div>

            <div className="form-grid">
              <div className="f-item" style={{ gridColumn: '1 / -1' }}>
                <label htmlFor="vrs-sku-filter">Lọc nhanh SKU / Tên sản phẩm</label>
                <div className="input-icon-wrap" style={{ marginBottom: 6 }}>
                  <span className="input-icon-left">
                    <Icon name="search" size={14} />
                  </span>
                  <input
                    id="vrs-sku-filter"
                    type="text"
                    style={{ paddingLeft: 32 }}
                    placeholder="Gõ mã SKU, tên sản phẩm hoặc ngành hàng..."
                    value={skuSearch}
                    onChange={(e) => setSkuSearch(e.target.value)}
                  />
                </div>
                <label htmlFor="vrs-sku-select">Chọn SKU ({filteredOffers.length}/{offers.length})</label>
                <select
                  id="vrs-sku-select"
                  value={selectedSkuCode}
                  onChange={(e) => setSelectedSkuCode(e.target.value)}
                >
                  {filteredOffers.length === 0 ? (
                    <option value="">Không có SKU khớp bộ lọc</option>
                  ) : (
                    filteredOffers.map((o) => (
                      <option key={o.skuCode} value={o.skuCode}>
                        [{o.skuCode}] {o.productName} · {fmtMoney(o.targetSalePriceVnd)} ({o.verdict})
                      </option>
                    ))
                  )}
                </select>
              </div>

              <div className="f-item">
                <label htmlFor="vrs-format">Định dạng video</label>
                <select id="vrs-format" value={format} onChange={(e) => setFormat(e.target.value)}>
                  {FORMAT_OPTIONS.map((f) => (
                    <option key={f.id} value={f.id}>{f.label}</option>
                  ))}
                </select>
              </div>

              <div className="f-item">
                <label htmlFor="vrs-tone">Tông giọng &amp; Nhịp dựng</label>
                <select id="vrs-tone" value={tone} onChange={(e) => setTone(e.target.value)}>
                  {TONE_OPTIONS.map((t) => (
                    <option key={t.id} value={t.id}>{t.label}</option>
                  ))}
                </select>
              </div>

              <div className="f-item" style={{ gridColumn: '1 / -1' }}>
                <label htmlFor="vrs-custom-hook">Hook tùy chỉnh 3 giây đầu (tùy chọn)</label>
                <input
                  id="vrs-custom-hook"
                  type="text"
                  placeholder="Ví dụ: Đừng mua giá đỡ cũ nếu chưa xem hết clip test tải 5kg này..."
                  value={customHook}
                  onChange={(e) => setCustomHook(e.target.value)}
                />
              </div>
            </div>

            {selectedOffer && (
              <div
                style={{
                  marginTop: 12,
                  padding: '9px 12px',
                  borderRadius: 9,
                  background: 'var(--brand-soft)',
                  border: '1px solid var(--brand-border)',
                  display: 'flex',
                  flexWrap: 'wrap',
                  gap: 10,
                  alignItems: 'center',
                  justifyContent: 'space-between'
                }}
              >
                <div style={{ fontSize: 12.2 }}>
                  <strong>{selectedOffer.productName}</strong>{' '}
                  <span className="muted">({selectedOffer.category})</span>
                </div>
                <div className="row mono" style={{ fontSize: 11.5 }}>
                  <span>Vốn: {fmtMoney(selectedOffer.activeLandedCostVnd)}</span>
                  <span>·</span>
                  <span>Bán: {fmtMoney(selectedOffer.targetSalePriceVnd)}</span>
                  <span>·</span>
                  <span style={{ color: 'var(--ok)', fontWeight: 700 }}>
                    Biên {Number(selectedOffer.netMarginPct || 0).toFixed(1)}%
                  </span>
                </div>
              </div>
            )}

            {scriptError && (
              <div className="login-error-alert" style={{ marginTop: 10 }}>
                <Icon name="alertTriangle" size={15} />
                <span>{scriptError}</span>
              </div>
            )}
          </div>

          {/* 2. Optional Product Photos */}
          <div className="card" style={{ marginBottom: 0 }}>
            <div className="card-header">
              <h3 className="card-title">
                <Icon name="eye" size={16} />
                <span>2. Ảnh sản phẩm tùy chọn ({uploadedImages.length})</span>
              </h3>
              {uploadedImages.length > 0 && (
                <button type="button" className="btn danger-ghost xs" onClick={handleClearImages}>
                  <Icon name="trash" size={12} />
                  <span>Xóa hết ảnh</span>
                </button>
              )}
            </div>

            <div className="row" style={{ justifyContent: 'space-between', marginBottom: uploadedImages.length ? 10 : 0 }}>
              <div style={{ flex: 1, minWidth: 220 }}>
                <input
                  ref={fileInputRef}
                  type="file"
                  accept="image/*"
                  multiple
                  aria-label="Tải ảnh sản phẩm gắn vào phân cảnh"
                  onChange={handleUploadImages}
                />
                <div className="muted" style={{ fontSize: 11.5, marginTop: 4 }}>
                  Hỗ trợ nhiều ảnh (JPG, PNG, WebP). Studio tự áp hiệu ứng Ken Burns zoom-in theo từng cảnh.
                </div>
              </div>
            </div>

            {uploadedImages.length > 0 && (
              <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8 }}>
                {uploadedImages.map((img, i) => (
                  <div
                    key={img.id}
                    style={{
                      width: 72,
                      borderRadius: 8,
                      border: '1px solid var(--border)',
                      overflow: 'hidden',
                      background: 'var(--surface-subtle)'
                    }}
                  >
                    <img
                      src={img.url}
                      alt={img.name}
                      style={{ width: '100%', height: 64, objectFit: 'cover', display: 'block' }}
                    />
                    <div
                      className="mono"
                      style={{
                        fontSize: 10,
                        padding: '2px 4px',
                        textAlign: 'center',
                        overflow: 'hidden',
                        textOverflow: 'ellipsis',
                        whiteSpace: 'nowrap'
                      }}
                    >
                      Ảnh #{i + 1}
                    </div>
                  </div>
                ))}
              </div>
            )}
          </div>

          {/* 3. Editable Scenes List */}
          <div className="card" style={{ marginBottom: 0 }}>
            <div className="card-header">
              <h3 className="card-title">
                <Icon name="edit" size={16} />
                <span>3. Phân cảnh chỉnh sửa trực tiếp ({editableScenes.length})</span>
              </h3>
              {scriptData?.title && (
                <span className="muted" style={{ fontSize: 11.8 }}>
                  {scriptData.title}
                </span>
              )}
            </div>

            {editableScenes.length === 0 ? (
              <div className="center muted" style={{ padding: '24px 12px' }}>
                {loadingScript
                  ? 'Đang tạo phân cảnh từ dữ liệu SKU...'
                  : 'Chọn SKU và bấm "Sinh kịch bản từ SKU" để bắt đầu chỉnh sửa phân cảnh.'}
              </div>
            ) : (
              <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
                {editableScenes.map((sc, idx) => {
                  const phaseInfo = getPhaseBadge(sc.phase);
                  const isActive = activeSceneIdx === idx;
                  return (
                    <div
                      key={`${sc.index ?? idx}-${idx}`}
                      onClick={() => setActiveSceneIdx(idx)}
                      style={{
                        border: `1.5px solid ${isActive ? sc.accentHex || 'var(--brand)' : 'var(--border)'}`,
                        borderRadius: 12,
                        padding: 12,
                        background: isActive ? 'var(--surface-subtle)' : '#fff',
                        transition: 'border-color .14s, background .14s'
                      }}
                    >
                      <div
                        className="row"
                        style={{ justifyContent: 'space-between', marginBottom: 10 }}
                      >
                        <div className="row" style={{ gap: 6 }}>
                          <span className="wf-step-num">Cảnh {idx + 1}</span>
                          <span className={`badge ${phaseInfo.cls}`}>{phaseInfo.label}</span>
                          <span className="mono muted" style={{ fontSize: 11.5 }}>
                            {sc.startSec ?? 0}s → {sc.endSec ?? 0}s
                          </span>
                        </div>

                        <div className="row" style={{ gap: 4 }}>
                          {uploadedImages.length > 0 && (
                            <select
                              aria-label={`Chọn ảnh cho Cảnh ${idx + 1}`}
                              value={sceneImageMap[idx] || ''}
                              onClick={(e) => e.stopPropagation()}
                              onChange={(e) =>
                                setSceneImageMap((prev) => ({
                                  ...prev,
                                  [idx]: e.target.value
                                }))
                              }
                              style={{ width: 'auto', padding: '3px 6px', fontSize: 11 }}
                            >
                              <option value="">Tự động (Ảnh #{(idx % uploadedImages.length) + 1})</option>
                              {uploadedImages.map((img, imgIdx) => (
                                <option key={img.id} value={img.id}>
                                  Ảnh #{imgIdx + 1}
                                </option>
                              ))}
                            </select>
                          )}
                          {ACCENT_SWATCHES.map((hex) => (
                            <button
                              key={hex}
                              type="button"
                              aria-label={`Chọn màu nhấn ${hex} cho Cảnh ${idx + 1}`}
                              onClick={(e) => {
                                e.stopPropagation();
                                updateSceneField(idx, 'accentHex', hex);
                              }}
                              style={{
                                width: 16,
                                height: 16,
                                borderRadius: '50%',
                                border:
                                  sc.accentHex === hex
                                    ? '2px solid #0f172a'
                                    : '1px solid rgba(15,23,42,0.2)',
                                background: hex,
                                cursor: 'pointer',
                                padding: 0
                              }}
                            />
                          ))}
                        </div>
                      </div>

                      <div className="form-grid" style={{ gap: 8 }}>
                        <div className="f-item">
                          <label>Headline (Chữ lớn trên video)</label>
                          <input
                            type="text"
                            value={sc.headline || ''}
                            onChange={(e) => updateSceneField(idx, 'headline', e.target.value)}
                          />
                        </div>
                        <div className="f-item">
                          <label>Badge nhãn nổi</label>
                          <input
                            type="text"
                            value={sc.badgeText || ''}
                            onChange={(e) => updateSceneField(idx, 'badgeText', e.target.value)}
                          />
                        </div>
                        <div className="f-item" style={{ gridColumn: '1 / -1' }}>
                          <label>Caption (Nhãn phụ đề)</label>
                          <input
                            type="text"
                            value={sc.caption || ''}
                            onChange={(e) => updateSceneField(idx, 'caption', e.target.value)}
                          />
                        </div>
                        <div className="f-item" style={{ gridColumn: '1 / -1' }}>
                          <label>Lời thoại / Phụ đề tiếng Việt (VoiceoverVi)</label>
                          <textarea
                            rows={2}
                            value={sc.voiceoverVi || ''}
                            onChange={(e) => updateSceneField(idx, 'voiceoverVi', e.target.value)}
                          />
                        </div>
                      </div>
                    </div>
                  );
                })}
              </div>
            )}
          </div>
        </div>

        {/* RIGHT PANEL: Real 9:16 Canvas Preview + WebM Renderer + Exports */}
        <div style={{ display: 'flex', flexDirection: 'column', gap: 16, position: 'sticky', top: 72 }}>
          <div className="card" style={{ marginBottom: 0 }}>
            <div className="card-header">
              <h3 className="card-title">
                <Icon name="zap" size={16} />
                <span>Studio Render 9:16 (540×960)</span>
              </h3>
              <button
                type="button"
                className={`btn xs ${previewPlaying ? 'danger-ghost' : 'ghost'}`}
                disabled={isRendering || editableScenes.length === 0}
                onClick={() => setPreviewPlaying((p) => !p)}
              >
                <Icon name={previewPlaying ? 'power' : 'play'} size={12} />
                <span>{previewPlaying ? 'Dừng xem thử' : 'Xem thử chuyển động'}</span>
              </button>
            </div>

            {/* Scene Scrubber Tabs */}
            {editableScenes.length > 0 && (
              <div className="pill-tabs" style={{ justifyContent: 'center', marginBottom: 14 }}>
                {editableScenes.map((sc, idx) => (
                  <button
                    key={`tab-${idx}`}
                    type="button"
                    className={`pill-tab ${activeSceneIdx === idx ? 'active' : ''}`}
                    onClick={() => {
                      setPreviewPlaying(false);
                      setActiveSceneIdx(idx);
                    }}
                  >
                    <span>Cảnh {idx + 1}</span>
                  </button>
                ))}
              </div>
            )}

            {/* Phone Bezel Frame holding 540x960 Canvas scaled cleanly to 270x480 */}
            <div style={{ display: 'flex', justifyContent: 'center', marginBottom: 14 }}>
              <div
                style={{
                  padding: 10,
                  borderRadius: 28,
                  background: '#0f172a',
                  border: '2px solid #334155',
                  boxShadow: '0 18px 36px -10px rgba(15, 23, 42, 0.45)',
                  display: 'inline-flex',
                  flexDirection: 'column',
                  alignItems: 'center'
                }}
              >
                <div
                  style={{
                    width: 64,
                    height: 5,
                    borderRadius: 99,
                    background: '#1e293b',
                    marginBottom: 8
                  }}
                />
                <canvas
                  ref={canvasRef}
                  width={540}
                  height={960}
                  style={{
                    width: 270,
                    height: 480,
                    borderRadius: 18,
                    display: 'block',
                    background: '#070b14'
                  }}
                />
              </div>
            </div>

            {/* Speed / Audio Options & Render Trigger */}
            <div className="filter-bar" style={{ marginBottom: 12 }}>
              <div className="f-item" style={{ flex: 2 }}>
                <label htmlFor="vrs-render-speed">Chế độ thời lượng xuất</label>
                <select
                  id="vrs-render-speed"
                  value={renderSpeed}
                  disabled={isRendering}
                  onChange={(e) => setRenderSpeed(e.target.value)}
                >
                  {RENDER_SPEED_OPTIONS.map((opt) => (
                    <option key={opt.id} value={opt.id}>{opt.label}</option>
                  ))}
                </select>
              </div>
              <div className="f-item" style={{ flex: 1, minWidth: 140, justifyContent: 'flex-end' }}>
                <label style={{ display: 'flex', alignItems: 'center', gap: 6, cursor: 'pointer', marginBottom: 8 }}>
                  <input
                    type="checkbox"
                    checked={includeAudio}
                    disabled={isRendering}
                    onChange={(e) => setIncludeAudio(e.target.checked)}
                  />
                  <span>Nhạc nền Synth</span>
                </label>
              </div>
            </div>

            <div className="row" style={{ gap: 8 }}>
              <button
                type="button"
                className="btn"
                style={{ flex: 1 }}
                disabled={isRendering || editableScenes.length === 0}
                onClick={handleStartRender}
              >
                <Icon name="play" size={15} />
                <span>{isRendering ? `Đang render ${renderProgress}%...` : 'Render Video .webm ngay'}</span>
              </button>
              {isRendering && (
                <button
                  type="button"
                  className="btn danger-ghost"
                  onClick={handleCancelRender}
                >
                  <Icon name="xCircle" size={15} />
                  <span>Dừng render</span>
                </button>
              )}
            </div>

            {/* Progress Bar */}
            {(isRendering || renderProgress > 0 || renderStatus) && (
              <div style={{ marginTop: 12 }}>
                <div className="match-wrap" style={{ marginBottom: 4 }}>
                  <div className="match-bar-track" style={{ height: 9 }}>
                    <div
                      className="match-bar-fill"
                      style={{ width: `${renderProgress}%`, transition: 'width .12s linear' }}
                    />
                  </div>
                  <span className="mono" style={{ fontSize: 12, fontWeight: 700, minWidth: 38, textAlign: 'right' }}>
                    {renderProgress}%
                  </span>
                </div>
                {renderStatus && (
                  <div className="muted" style={{ fontSize: 11.8 }}>
                    {renderStatus}
                  </div>
                )}
              </div>
            )}

            {/* Rendered Video Player & Download */}
            {videoResult?.url && (
              <div
                style={{
                  marginTop: 14,
                  padding: 12,
                  borderRadius: 12,
                  border: '1px solid var(--ok-border)',
                  background: 'var(--ok-bg)'
                }}
              >
                <div className="row" style={{ justifyContent: 'space-between', marginBottom: 10 }}>
                  <div className="row" style={{ gap: 6 }}>
                    <Icon name="checkCircle" size={16} />
                    <strong style={{ color: 'var(--ok)' }}>Video .webm đã xuất xong</strong>
                  </div>
                  <span className="mono" style={{ fontSize: 11.5 }}>
                    {videoResult.sizeKb} KB · {videoResult.durationSec}s
                  </span>
                </div>
                <div className="muted mono" style={{ fontSize: 10.8, marginBottom: 8 }}>
                  Codec: {videoResult.mimeType}
                </div>
                <video
                  controls
                  playsInline
                  src={videoResult.url}
                  style={{
                    width: '100%',
                    maxHeight: 340,
                    borderRadius: 10,
                    background: '#000',
                    marginBottom: 10
                  }}
                />
                <a
                  href={videoResult.url}
                  download={`${(selectedOffer?.skuCode || 'video').toLowerCase()}-9x16.webm`}
                  className="btn"
                  style={{ width: '100%' }}
                >
                  <Icon name="download" size={15} />
                  <span>Tải Video .webm</span>
                </a>
              </div>
            )}
          </div>

          {/* Export SRT, Hashtags & Docker FFmpeg Blueprint */}
          <div className="card" style={{ marginBottom: 0 }}>
            <div className="card-header">
              <h3 className="card-title">
                <Icon name="download" size={16} />
                <span>Xuất Phụ đề, Hashtags &amp; Pipeline Batch</span>
              </h3>
            </div>

            <div className="row" style={{ gap: 8, marginBottom: hashtagsText ? 10 : 0 }}>
              <button
                type="button"
                className="btn ghost sm"
                disabled={!editableScenes.length && !scriptData?.srtContent}
                onClick={handleDownloadSrt}
              >
                <Icon name="download" size={14} />
                <span>Tải phụ đề .srt</span>
              </button>
              <button
                type="button"
                className="btn ghost sm"
                disabled={!hashtagsText}
                onClick={() => handleCopyText(hashtagsText, 'Đã copy bộ Hashtags.')}
              >
                <Icon name="copy" size={14} />
                <span>Copy Hashtags</span>
              </button>
              <button
                type="button"
                className="btn gray sm"
                disabled={!scriptData?.dockerPipelineScript}
                onClick={() => setDockerOpen((v) => !v)}
              >
                <Icon name="terminal" size={14} />
                <span>Docker + FFmpeg Batch Blueprint</span>
              </button>
            </div>

            {hashtagsText && (
              <div className="code-box" title={hashtagsText} style={{ marginBottom: dockerOpen ? 10 : 0 }}>
                {hashtagsText}
              </div>
            )}

            {dockerOpen && scriptData?.dockerPipelineScript && (
              <div style={{ marginTop: 10 }}>
                <div className="row" style={{ justifyContent: 'space-between', marginBottom: 6 }}>
                  <span className="muted" style={{ fontSize: 11.5 }}>
                    Script batch render phía máy chủ (FFmpeg + Docker)
                  </span>
                  <div className="row" style={{ gap: 6 }}>
                    <button
                      type="button"
                      className="btn ghost xs"
                      onClick={() =>
                        handleCopyText(
                          scriptData.dockerPipelineScript,
                          'Đã copy Docker + FFmpeg Batch Script.'
                        )
                      }
                    >
                      <Icon name="copy" size={12} />
                      <span>Copy</span>
                    </button>
                    <button
                      type="button"
                      className="btn ghost xs"
                      onClick={handleDownloadDockerScript}
                    >
                      <Icon name="download" size={12} />
                      <span>Tải .sh</span>
                    </button>
                  </div>
                </div>
                <pre className="console-pre" style={{ maxHeight: 240, overflowY: 'auto' }}>
                  {scriptData.dockerPipelineScript}
                </pre>
              </div>
            )}
          </div>
        </div>
      </div>
    </div>
  );
}
