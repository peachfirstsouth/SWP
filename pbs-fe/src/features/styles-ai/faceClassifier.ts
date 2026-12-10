import type { PublicServiceItem } from '../../types/catalog';

export type FaceShape = 'round' | 'long' | 'square' | 'oval' | 'heart';
export type HairType = 'straight' | 'wavy' | 'thick' | 'thin';

export interface FaceRatios {
  r1LengthToCheek: number;
  r2JawToCheek: number;
  r3ForeheadToCheek: number;
  r4ForeheadToJaw: number;
}

export interface FaceShapeMeta {
  id: FaceShape;
  label: string;
  hint: string;
}

export const FACE_SHAPES: FaceShapeMeta[] = [
  { id: 'oval', label: 'Mặt trái xoan (Oval)', hint: 'Tỉ lệ hài hòa, hợp hầu hết kiểu tóc nam cổ điển và hiện đại.' },
  { id: 'round', label: 'Mặt tròn (Round)', hint: 'Chiều dài và ngang gần bằng nhau; nên tạo độ phồng đỉnh đầu, gọn hai bên.' },
  { id: 'square', label: 'Mặt vuông (Square)', hint: 'Quai hàm góc cạnh mạnh mẽ; hợp kiểu fade sắc nét hoặc vuốt rũ nhẹ.' },
  { id: 'long', label: 'Mặt dài (Long)', hint: 'Chiều dài vượt trội; nên giữ độ dày vừa phải hai bên, tránh dựng quá cao.' },
  { id: 'heart', label: 'Mặt trái tim (Heart)', hint: 'Trán rộng, cằm gọn; hợp tóc mái mềm cân đối phần trán.' },
];

export const HAIR_TYPES: Array<{ id: HairType; label: string }> = [
  { id: 'straight', label: 'Tóc thẳng, mềm' },
  { id: 'thick', label: 'Tóc dày, cứng / chỉa' },
  { id: 'wavy', label: 'Tóc gợn sóng / xoăn nhẹ' },
  { id: 'thin', label: 'Tóc mỏng / thưa' },
];

interface StyleCatalogEntry {
  name: string;
  reason: string;
  keywords: string[];
  shapes: FaceShape[];
  hairs: HairType[];
}

const STYLE_CATALOG: StyleCatalogEntry[] = [
  {
    name: 'Classic Side Part',
    reason: 'Chia ngôi lịch lãm, cân đối trán và thái dương, dễ chăm sóc hàng ngày.',
    keywords: ['cắt', 'classic', 'combo'],
    shapes: ['oval', 'square', 'heart', 'long'],
    hairs: ['straight', 'thick', 'wavy'],
  },
  {
    name: 'Textured Crop Fade',
    reason: 'Gọn gàng hai bên, tỉa layer đỉnh đầu tạo chiều sâu tự nhiên.',
    keywords: ['cắt', 'fade', 'crop'],
    shapes: ['round', 'square', 'oval'],
    hairs: ['thick', 'thin', 'straight'],
  },
  {
    name: 'Pompadour Taper',
    reason: 'Tạo độ phồng đỉnh giúp gương mặt thon dài và sắc nét hơn.',
    keywords: ['cắt', 'tạo kiểu', 'combo'],
    shapes: ['round', 'oval', 'square'],
    hairs: ['thick', 'straight', 'wavy'],
  },
  {
    name: 'Two-Block Layer',
    reason: 'Phần mái rũ mềm giúp cân bằng trán rộng và giảm cảm giác mặt dài.',
    keywords: ['uốn', 'layer', 'cắt'],
    shapes: ['long', 'heart', 'oval'],
    hairs: ['straight', 'thin', 'wavy'],
  },
  {
    name: 'Comma Hair (Mái dấu phẩy)',
    reason: 'Ôm nhẹ hai bên thái dương, che khuyết điểm trán và tạo vẻ trẻ trung.',
    keywords: ['uốn', 'combo', 'cắt'],
    shapes: ['heart', 'long', 'round'],
    hairs: ['straight', 'wavy', 'thin'],
  },
  {
    name: 'Buzz / Crew Cut',
    reason: 'Tôn đường nét góc cạnh quai hàm, mát mẻ và không cần tạo kiểu cầu kỳ.',
    keywords: ['cắt', 'gội'],
    shapes: ['square', 'oval', 'round'],
    hairs: ['thick', 'thin', 'straight'],
  },
];

interface LandmarkPoint {
  x: number;
  y: number;
}

const dist = (a: LandmarkPoint, b: LandmarkPoint) => Math.hypot(a.x - b.x, a.y - b.y);

// Compute R1..R4 from MediaPipe 468-point Face Landmarker indices
export function classifyFaceFromLandmarks(landmarks: LandmarkPoint[]): { shape: FaceShape; ratios: FaceRatios } {
  const foreheadWidth = dist(landmarks[103], landmarks[332]);
  const cheekWidth = Math.max(dist(landmarks[234], landmarks[454]), 0.0001);
  const jawWidth = Math.max(dist(landmarks[172], landmarks[397]), 0.0001);
  const faceLength = dist(landmarks[10], landmarks[152]);

  const ratios: FaceRatios = {
    r1LengthToCheek: Number((faceLength / cheekWidth).toFixed(2)),
    r2JawToCheek: Number((jawWidth / cheekWidth).toFixed(2)),
    r3ForeheadToCheek: Number((foreheadWidth / cheekWidth).toFixed(2)),
    r4ForeheadToJaw: Number((foreheadWidth / jawWidth).toFixed(2)),
  };

  let shape: FaceShape = 'oval';
  if (ratios.r1LengthToCheek >= 1.52) {
    shape = 'long';
  } else if (ratios.r4ForeheadToJaw >= 1.18 && ratios.r3ForeheadToCheek >= 0.88) {
    shape = 'heart';
  } else if (ratios.r2JawToCheek >= 0.84 && ratios.r1LengthToCheek <= 1.38) {
    shape = 'square';
  } else if (ratios.r1LengthToCheek <= 1.24) {
    shape = 'round';
  }

  return { shape, ratios };
}

export function classifyFromQuiz(
  forehead: 'wide' | 'medium' | 'narrow',
  jaw: 'angular' | 'rounded' | 'pointed',
  length: 'long' | 'balanced' | 'short',
): FaceShape {
  if (length === 'long') return 'long';
  if (forehead === 'wide' && jaw === 'pointed') return 'heart';
  if (jaw === 'angular') return 'square';
  if (length === 'short' && jaw === 'rounded') return 'round';
  return 'oval';
}

export interface StyleRecommendation {
  name: string;
  reason: string;
  serviceId: number | null;
  serviceName: string | null;
}

export function recommendStyles(
  face: FaceShape,
  hair: HairType,
  services: PublicServiceItem[],
): StyleRecommendation[] {
  const scored = STYLE_CATALOG.map((entry) => ({
    entry,
    score: (entry.shapes.includes(face) ? 2 : 0) + (entry.hairs.includes(hair) ? 1 : 0),
  }))
    .sort((a, b) => b.score - a.score)
    .slice(0, 3);

  const fallbackService = services[0] ?? null;
  return scored.map(({ entry }) => {
    const matched =
      services.find((svc) =>
        entry.keywords.some((kw) => svc.name.toLowerCase().includes(kw)),
      ) ?? fallbackService;
    return {
      name: entry.name,
      reason: entry.reason,
      serviceId: matched?.serviceId ?? null,
      serviceName: matched?.name ?? null,
    };
  });
}
