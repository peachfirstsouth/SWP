export type FaceShape = 'round' | 'long' | 'square' | 'oval' | 'heart';
export type HairTexture = 'straight' | 'wavy' | 'thick' | 'thin';

export interface FaceShapeMeta {
  id: FaceShape;
  label: string;
  desc: string;
}

export const FACE_SHAPES: Record<FaceShape, FaceShapeMeta> = {
  oval: { id: 'oval', label: 'Mặt Trái Xoan (Oval)', desc: 'Tỉ lệ cân đối giữa trán, gò má và hàm — hợp hầu hết các kiểu tóc.' },
  round: { id: 'round', label: 'Mặt Tròn (Round)', desc: 'Chiều dài và chiều rộng gần bằng nhau, đường hàm mềm mại.' },
  square: { id: 'square', label: 'Mặt Vuông (Square)', desc: 'Đường xương hàm góc cạnh và chiều rộng trán – hàm tương đương.' },
  long: { id: 'long', label: 'Mặt Dài (Long)', desc: 'Chiều dài khuôn mặt nổi trội hơn rõ rệt so với chiều rộng gò má.' },
  heart: { id: 'heart', label: 'Mặt Trái Tim (Heart)', desc: 'Trán và gò má rộng, thon dần về phía cằm.' },
};

export interface StyleRecommendation {
  name: string;
  reason: string;
  serviceHint: string;
}

interface LandmarkPoint {
  x: number;
  y: number;
}

function dist(a: LandmarkPoint, b: LandmarkPoint): number {
  return Math.hypot(a.x - b.x, a.y - b.y);
}

/**
 * Computes geometric ratios R1..R4 from MediaPipe FaceLandmarker 468 landmarks:
 * - foreheadWidth: 54 <-> 284
 * - cheekWidth: 234 <-> 454
 * - jawWidth: 172 <-> 397
 * - faceHeight: 10 <-> 152
 */
export function classifyFromLandmarks(landmarks: LandmarkPoint[]): FaceShape {
  const forehead = dist(landmarks[54], landmarks[284]);
  const cheek = dist(landmarks[234], landmarks[454]);
  const jaw = dist(landmarks[172], landmarks[397]);
  const height = dist(landmarks[10], landmarks[152]);

  if (cheek <= 0 || height <= 0) return 'oval';

  const r1LengthToWidth = height / cheek; // R1
  const r2JawToCheek = jaw / cheek;       // R2
  const r3ForeheadToJaw = forehead / jaw; // R3
  const r4ForeheadToCheek = forehead / cheek; // R4

  if (r1LengthToWidth >= 1.52) return 'long';
  if (r3ForeheadToJaw >= 1.22 && r4ForeheadToCheek >= 0.86) return 'heart';
  if (r2JawToCheek >= 0.86 && r1LengthToWidth < 1.38) return 'square';
  if (r1LengthToWidth <= 1.24 && r2JawToCheek < 0.86) return 'round';
  return 'oval';
}

export function classifyFromQuiz(lengthAns: 'short' | 'balanced' | 'long', jawAns: 'soft' | 'angular' | 'pointed', foreheadAns: 'wide' | 'even'): FaceShape {
  if (lengthAns === 'long') return 'long';
  if (jawAns === 'pointed' && foreheadAns === 'wide') return 'heart';
  if (jawAns === 'angular') return 'square';
  if (lengthAns === 'short' && jawAns === 'soft') return 'round';
  return 'oval';
}

const STYLE_MAP: Record<FaceShape, Record<HairTexture, StyleRecommendation[]>> = {
  oval: {
    straight: [
      { name: 'Classic Side Part', reason: 'Tôn trọn tỉ lệ cân đối của mặt trái xoan, gọn gàng lịch lãm.', serviceHint: 'Signature' },
      { name: 'Executive Taper Fade', reason: 'Chuyển màu mai mượt mà, dễ tạo kiểu hằng ngày.', serviceHint: 'Combo' },
      { name: 'Slick Back Cổ Điển', reason: 'Phong cách Victorian đậm chất Phantom Barber.', serviceHint: 'Signature' },
    ],
    wavy: [
      { name: 'Textured Quiff', reason: 'Tận dụng độ gợn sóng tự nhiên tạo phồng đỉnh đầu.', serviceHint: 'Signature' },
      { name: 'Medium Flow', reason: 'Giữ nét phóng khoáng, tôn đường nét khuôn mặt.', serviceHint: 'Combo' },
      { name: 'Premlock / Uốn Sóng Nhẹ', reason: 'Tăng kết cấu và độ giữ nếp cả ngày.', serviceHint: 'Uốn' },
    ],
    thick: [
      { name: 'Low Fade Pompadour', reason: 'Giảm độ dày hai bên, giữ form bồng bềnh phía trên.', serviceHint: 'Signature' },
      { name: 'French Crop Textured', reason: 'Tỉa layer giảm trọng lượng tóc dày cực mát mẻ.', serviceHint: 'Signature' },
      { name: 'Combo Cắt + Gội Thư Giãn', reason: 'Tạo form gọn gàng kết hợp chăm sóc da đầu.', serviceHint: 'Combo' },
    ],
    thin: [
      { name: 'Textured Crop Mái Ngắn', reason: 'Tạo hiệu ứng tóc dày hơn ở phần đỉnh.', serviceHint: 'Signature' },
      { name: 'Uốn Phồng Chân Tóc', reason: 'Cải thiện độ bồng bềnh rõ rệt cho chất tóc mảnh.', serviceHint: 'Uốn' },
      { name: 'Side Part Rẽ 7/3 Nhẹ', reason: 'Dễ giữ nếp bằng sáp mờ Matte Clay.', serviceHint: 'Signature' },
    ],
  },
  round: {
    straight: [
      { name: 'High Fade Quiff', reason: 'Tăng chiều cao phần đỉnh giúp gương mặt thon dài hơn.', serviceHint: 'Signature' },
      { name: 'Faux Hawk Gọn', reason: 'Tạo trục dọc sắc nét cân bằng đường hàm tròn.', serviceHint: 'Signature' },
      { name: 'Side Part Vuốt Dựng', reason: 'Mở góc trán tạo cảm giác góc cạnh.', serviceHint: 'Combo' },
    ],
    wavy: [
      { name: 'High Taper Curly Top', reason: 'Hai bên cắt sát giúp gương mặt thanh thoát.', serviceHint: 'Signature' },
      { name: 'Pompadour Gợn Sóng', reason: 'Tăng độ cao đỉnh đầu tự nhiên.', serviceHint: 'Combo' },
      { name: 'Uốn Layer Đứng Form', reason: 'Giữ nếp dọc không bị xẹp hai bên.', serviceHint: 'Uốn' },
    ],
    thick: [
      { name: 'Skin Fade Angular Fringe', reason: 'Giảm bề ngang hai bên tối đa cho mặt tròn.', serviceHint: 'Signature' },
      { name: 'Spiky Textured', reason: 'Tạo góc cạnh mạnh mẽ ở phần mái.', serviceHint: 'Signature' },
      { name: 'Combo Cắt + Cạo Mặt', reason: 'Định hình viền râu & tóc sắc nét.', serviceHint: 'Combo' },
    ],
    thin: [
      { name: 'Uốn Phồng Quiff', reason: 'Tăng chiều cao đỉnh mà không cần quá nhiều sáp.', serviceHint: 'Uốn' },
      { name: 'Mid Fade Short Top', reason: 'Gọn gàng, tạo cảm giác khuôn mặt dài hơn.', serviceHint: 'Signature' },
      { name: 'Side Swept Taper', reason: 'Đường rẽ chéo tạo chiều sâu khuôn mặt.', serviceHint: 'Signature' },
    ],
  },
  square: {
    straight: [
      { name: 'Classic Buzz / Crew Cut', reason: 'Tôn xương hàm nam tính đặc trưng của mặt vuông.', serviceHint: 'Signature' },
      { name: 'Low Fade Side Part', reason: 'Lịch lãm, làm mềm nhẹ góc trán.', serviceHint: 'Combo' },
      { name: 'Slick Back Taper', reason: 'Nét cổ điển sang trọng, rất hợp hàm góc cạnh.', serviceHint: 'Signature' },
    ],
    wavy: [
      { name: 'Messy Quiff', reason: 'Độ bồng tự nhiên cân bằng đường hàm vuông vức.', serviceHint: 'Signature' },
      { name: 'Medium Layered Side Part', reason: 'Tạo độ mềm mại tinh tế ở phần mai.', serviceHint: 'Combo' },
      { name: 'Uốn Sóng Rủ Nhẹ', reason: 'Tăng nét lãng tử cho khuôn mặt góc cạnh.', serviceHint: 'Uốn' },
    ],
    thick: [
      { name: 'Classic Taper Pompadour', reason: 'Kiểm soát độ dày tốt, giữ phong thái quý ông.', serviceHint: 'Signature' },
      { name: 'Textured Ivy League', reason: 'Ngắn gọn, sắc sảo, tôn đường nét hàm.', serviceHint: 'Signature' },
      { name: 'Combo Cắt + Cạo Râu', reason: 'Hoàn thiện diện mạo sắc nét toàn diện.', serviceHint: 'Combo' },
    ],
    thin: [
      { name: 'Short Textured Crop', reason: 'Tạo mật độ tóc đầy đặn ở đỉnh đầu.', serviceHint: 'Signature' },
      { name: 'Classic Crew Taper', reason: 'Cắt gọn giúp tóc mảnh trông khỏe và đều hơn.', serviceHint: 'Signature' },
      { name: 'Uốn Phồng Tự Nhiên', reason: 'Bổ sung độ dày và giữ form suốt ngày dài.', serviceHint: 'Uốn' },
    ],
  },
  long: {
    straight: [
      { name: 'French Crop Mái Bằng', reason: 'Phần mái rủ nhẹ giúp rút ngắn tỉ lệ chiều dài mặt.', serviceHint: 'Signature' },
      { name: 'Two-Block Classic', reason: 'Giữ độ dày vừa phải hai bên để cân bằng bề ngang.', serviceHint: 'Combo' },
      { name: 'Side Swept Fringe', reason: 'Mái chéo mềm mại giảm cảm giác trán cao.', serviceHint: 'Signature' },
    ],
    wavy: [
      { name: 'Curly Fringe Medium', reason: 'Tạo độ phồng ngang tự nhiên rất hợp mặt dài.', serviceHint: 'Signature' },
      { name: 'Middle Part 5/5', reason: 'Chia khung cân đối gò má và trán.', serviceHint: 'Combo' },
      { name: 'Uốn Layer Rủ Mái', reason: 'Giữ nếp gợn mềm, che khuyết điểm trán cao.', serviceHint: 'Uốn' },
    ],
    thick: [
      { name: 'Scissor Cut Classic', reason: 'Cắt kéo giữ độ dày hai bên hài hòa tỉ lệ mặt dài.', serviceHint: 'Signature' },
      { name: 'Low Taper Fringe', reason: 'Tránh fade quá cao gây kéo dài khuôn mặt.', serviceHint: 'Signature' },
      { name: 'Combo Cắt + Gội', reason: 'Làm mượt tóc dày và tạo mái tự nhiên.', serviceHint: 'Combo' },
    ],
    thin: [
      { name: 'Textured Fringe', reason: 'Che trán tự nhiên và tăng độ dày phần mái.', serviceHint: 'Signature' },
      { name: 'Uốn Sóng Rủ 6/4', reason: 'Tăng bề ngang thị giác giúp khuôn mặt cân đối hơn.', serviceHint: 'Uốn' },
      { name: 'Low Taper Side Part', reason: 'Giữ chiều dài hai bên cân bằng.', serviceHint: 'Signature' },
    ],
  },
  heart: {
    straight: [
      { name: 'Side Part Rủ Nhẹ', reason: 'Làm mềm bề rộng trán và cân bằng phần cằm thon.', serviceHint: 'Signature' },
      { name: 'Medium Taper', reason: 'Giữ độ dài vừa phải ở gáy và mai tạo sự hài hòa.', serviceHint: 'Combo' },
      { name: 'Textured Fringe', reason: 'Mái tỉa nhẹ che bớt độ rộng hai bên trán.', serviceHint: 'Signature' },
    ],
    wavy: [
      { name: 'Wavy Side Swept', reason: 'Độ gợn mềm làm dịu tỉ lệ trán rộng – cằm nhọn.', serviceHint: 'Signature' },
      { name: 'Medium Flow', reason: 'Tạo khối hài hòa quanh đường hàm.', serviceHint: 'Combo' },
      { name: 'Uốn Sóng Lơi', reason: 'Tạo độ bồng tự nhiên quanh thái dương.', serviceHint: 'Uốn' },
    ],
    thick: [
      { name: 'Scissor Taper Classic', reason: 'Không fade quá sát để tránh nhấn mạnh trán rộng.', serviceHint: 'Signature' },
      { name: 'Layered Quiff Nhẹ', reason: 'Tỉa gọn phần đỉnh, giữ mái tự nhiên.', serviceHint: 'Signature' },
      { name: 'Combo Cắt + Gội + Cạo', reason: 'Nuôi râu ngắn giúp phần cằm đầy đặn hơn.', serviceHint: 'Combo' },
    ],
    thin: [
      { name: 'Textured Side Fringe', reason: 'Mái mỏng tạo cảm giác trán thanh thoát.', serviceHint: 'Signature' },
      { name: 'Uốn Phồng 7/3', reason: 'Tạo độ bồng đều từ trán xuống mai.', serviceHint: 'Uốn' },
      { name: 'Classic Taper Cut', reason: 'Form cổ điển gọn gàng dễ chăm sóc.', serviceHint: 'Signature' },
    ],
  },
};

export function recommendStyles(face: FaceShape, hair: HairTexture): StyleRecommendation[] {
  return STYLE_MAP[face][hair].slice(0, 3);
}
