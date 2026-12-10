import { useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { FaceLandmarker, FilesetResolver } from '@mediapipe/tasks-vision';
import { catalogApi } from '../../api/catalog.api';
import ui from '../../layouts/Layouts.module.css';
import s from './StylesAiPage.module.css';
import {
  classifyFaceFromLandmarks,
  classifyFromQuiz,
  FACE_SHAPES,
  HAIR_TYPES,
  recommendStyles,
  type FaceRatios,
  type FaceShape,
  type HairType,
} from './faceClassifier';

let cachedLandmarker: FaceLandmarker | null = null;

async function getOfflineLandmarker(): Promise<FaceLandmarker> {
  if (cachedLandmarker) return cachedLandmarker;
  const vision = await FilesetResolver.forVisionTasks('/mediapipe/wasm');
  cachedLandmarker = await FaceLandmarker.createFromOptions(vision, {
    baseOptions: { modelAssetPath: '/mediapipe/face_landmarker.task' },
    runningMode: 'IMAGE',
    numFaces: 1,
  });
  return cachedLandmarker;
}

export function StylesAiPage() {
  const navigate = useNavigate();
  const servicesQ = useQuery({ queryKey: ['public-services'], queryFn: catalogApi.getServices });
  const activeServices = (servicesQ.data ?? []).flatMap((c) => c.services);

  const [showConsent, setShowConsent] = useState(false);
  const [consented, setConsented] = useState(false);
  const [mode, setMode] = useState<'scan' | 'quiz'>('scan');
  const [cameraOn, setCameraOn] = useState(false);
  const [scanning, setScanning] = useState(false);
  const [scanError, setScanError] = useState<string | null>(null);

  const [detectedShape, setDetectedShape] = useState<FaceShape | null>(null);
  const [ratios, setRatios] = useState<FaceRatios | null>(null);
  const [overrideOpen, setOverrideOpen] = useState(false);
  const [hairType, setHairType] = useState<HairType>('straight');

  const [qForehead, setQForehead] = useState<'wide' | 'medium' | 'narrow'>('medium');
  const [qJaw, setQJaw] = useState<'angular' | 'rounded' | 'pointed'>('rounded');
  const [qLength, setQLength] = useState<'long' | 'balanced' | 'short'>('balanced');

  const videoRef = useRef<HTMLVideoElement | null>(null);
  const streamRef = useRef<MediaStream | null>(null);

  const stopCamera = () => {
    streamRef.current?.getTracks().forEach((t) => t.stop());
    streamRef.current = null;
    setCameraOn(false);
  };

  useEffect(() => () => stopCamera(), []);

  const startCamera = async () => {
    setScanError(null);
    try {
      const stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'user' } });
      streamRef.current = stream;
      setCameraOn(true);
      if (videoRef.current) {
        videoRef.current.srcObject = stream;
        await videoRef.current.play();
      }
    } catch {
      setScanError('Không thể mở camera. Bạn có thể tải ảnh từ máy hoặc dùng Phương án B (3 câu hỏi nhanh).');
    }
  };

  const analyzeImageElement = async (source: HTMLImageElement | HTMLCanvasElement) => {
    setScanning(true);
    setScanError(null);
    try {
      const landmarker = await getOfflineLandmarker();
      const result = landmarker.detect(source);
      if (!result.faceLandmarks || result.faceLandmarks.length === 0) {
        setScanError('Không phát hiện khuôn mặt trong ảnh. Vui lòng chụp lại chính diện, đủ ánh sáng.');
        return;
      }
      const { shape, ratios: nextRatios } = classifyFaceFromLandmarks(result.faceLandmarks[0]);
      setDetectedShape(shape);
      setRatios(nextRatios);
      setOverrideOpen(false);
    } catch {
      setScanError('Không thể phân tích ảnh trên trình duyệt. Hãy thử tải ảnh khác hoặc dùng Phương án B.');
    } finally {
      setScanning(false);
    }
  };

  const handleCaptureCamera = async () => {
    const video = videoRef.current;
    if (!video || video.videoWidth === 0) return;
    const canvas = document.createElement('canvas');
    canvas.width = video.videoWidth;
    canvas.height = video.videoHeight;
    canvas.getContext('2d')?.drawImage(video, 0, 0);
    await analyzeImageElement(canvas);
    stopCamera();
  };

  const handleFileChange = (file: File | undefined) => {
    if (!file) return;
    setScanError(null);
    const reader = new FileReader();
    reader.onload = () => {
      const img = new Image();
      img.onload = () => void analyzeImageElement(img);
      img.src = String(reader.result);
    };
    reader.readAsDataURL(file);
  };

  const handleQuizSubmit = () => {
    setDetectedShape(classifyFromQuiz(qForehead, qJaw, qLength));
    setRatios(null);
    setOverrideOpen(false);
  };

  const selectedMeta = FACE_SHAPES.find((f) => f.id === detectedShape) ?? null;
  const recommendations = detectedShape ? recommendStyles(detectedShape, hairType, activeServices) : [];

  return (
    <section>
      <h1 className={ui.pageTitle}>Gợi ý Kiểu tóc bằng AI Offline</h1>
      <p className={ui.pageLead}>
        Phân tích dáng mặt hoàn toàn trên trình duyệt bằng MediaPipe — ảnh không rời khỏi thiết bị của bạn (0 request ảnh lên server).
      </p>

      <div className={s.privacyBar}>
        Cam kết quyền riêng tư (Nghị định 13/2023): Ảnh khuôn mặt chỉ xử lý tạm trong bộ nhớ trình duyệt, không lưu trữ và hoạt động ngay cả khi tắt mạng.
      </div>

      <div className={s.modeTabs}>
        <button
          type="button"
          className={mode === 'scan' ? ui.btnPrimary : ui.btnSecondary}
          onClick={() => {
            setMode('scan');
            if (!consented) setShowConsent(true);
          }}
        >
          Quét mặt gợi ý kiểu tóc
        </button>
        <button
          type="button"
          className={mode === 'quiz' ? ui.btnPrimary : ui.btnSecondary}
          onClick={() => {
            stopCamera();
            setMode('quiz');
          }}
        >
          Phương án B: 3 câu hỏi nhanh (không cần camera)
        </button>
      </div>

      {mode === 'scan' && consented && (
        <div className={s.panel}>
          <div className={s.cameraBox}>
            {cameraOn && <video ref={videoRef} className={s.video} muted playsInline />}
            <div className={s.btnRow}>
              {!cameraOn ? (
                <button type="button" className={ui.btnPrimary} onClick={() => void startCamera()}>
                  Mở camera chụp ảnh
                </button>
              ) : (
                <>
                  <button type="button" className={ui.btnPrimary} onClick={() => void handleCaptureCamera()} disabled={scanning}>
                    {scanning ? 'Đang phân tích...' : 'Chụp & phân tích'}
                  </button>
                  <button type="button" className={ui.btnSecondary} onClick={stopCamera}>Tắt camera</button>
                </>
              )}
              <label className={ui.btnSecondary}>
                Tải ảnh từ máy
                <input
                  type="file"
                  accept="image/jpeg,image/png,image/webp"
                  hidden
                  onChange={(e) => handleFileChange(e.target.files?.[0])}
                />
              </label>
            </div>
            {scanError && <div className={s.errorBox}>{scanError}</div>}
          </div>
        </div>
      )}

      {mode === 'quiz' && (
        <div className={s.panel}>
          <div className={s.quizGrid}>
            <div>
              <label className={s.fieldLabel} htmlFor="q-forehead">1. Độ rộng vùng trán</label>
              <select id="q-forehead" className={s.select} value={qForehead} onChange={(e) => setQForehead(e.target.value as 'wide' | 'medium' | 'narrow')}>
                <option value="wide">Trán rộng</option>
                <option value="medium">Trán trung bình</option>
                <option value="narrow">Trán hẹp</option>
              </select>
            </div>
            <div>
              <label className={s.fieldLabel} htmlFor="q-jaw">2. Đường quai hàm</label>
              <select id="q-jaw" className={s.select} value={qJaw} onChange={(e) => setQJaw(e.target.value as 'angular' | 'rounded' | 'pointed')}>
                <option value="angular">Vuông, góc cạnh</option>
                <option value="rounded">Mềm, tròn</option>
                <option value="pointed">Thon, cằm nhọn</option>
              </select>
            </div>
            <div>
              <label className={s.fieldLabel} htmlFor="q-length">3. Tỉ lệ chiều dài mặt</label>
              <select id="q-length" className={s.select} value={qLength} onChange={(e) => setQLength(e.target.value as 'long' | 'balanced' | 'short')}>
                <option value="long">Dài rõ rệt</option>
                <option value="balanced">Cân đối</option>
                <option value="short">Ngắn / tròn</option>
              </select>
            </div>
          </div>
          <button type="button" className={ui.btnPrimary} onClick={handleQuizSubmit}>
            Xác định dáng mặt &amp; gợi ý kiểu tóc
          </button>
        </div>
      )}

      {selectedMeta && (
        <div className={s.panel}>
          <div className={s.btnRow}>
            <div>
              <h2 className={s.modalTitle}>Dáng mặt: {selectedMeta.label}</h2>
              <p>{selectedMeta.hint}</p>
              {ratios && (
                <p className={s.ratios}>
                  Tỉ lệ hình học: R1={ratios.r1LengthToCheek} · R2={ratios.r2JawToCheek} · R3={ratios.r3ForeheadToCheek} · R4={ratios.r4ForeheadToJaw}
                </p>
              )}
            </div>
            <button type="button" className={ui.btnSecondary} onClick={() => setOverrideOpen((v) => !v)}>
              Đổi nếu sai
            </button>
          </div>

          {overrideOpen && (
            <div className={s.chips}>
              {FACE_SHAPES.map((shape) => (
                <button
                  key={shape.id}
                  type="button"
                  className={shape.id === detectedShape ? s.chipActive : s.chip}
                  onClick={() => {
                    setDetectedShape(shape.id);
                    setOverrideOpen(false);
                  }}
                >
                  {shape.label}
                </button>
              ))}
            </div>
          )}

          <p className={s.fieldLabel}>Chọn chất tóc của bạn:</p>
          <div className={s.chips}>
            {HAIR_TYPES.map((ht) => (
              <button
                key={ht.id}
                type="button"
                className={ht.id === hairType ? s.chipActive : s.chip}
                onClick={() => setHairType(ht.id)}
              >
                {ht.label}
              </button>
            ))}
          </div>

          <div className={s.resultGrid}>
            {recommendations.map((rec) => (
              <article key={rec.name} className={s.recCard}>
                <div>
                  <h3 className={s.recTitle}>{rec.name}</h3>
                  <p>{rec.reason}</p>
                </div>
                <button
                  type="button"
                  className={ui.btnPrimary}
                  onClick={() => navigate(rec.serviceId ? `/book?serviceId=${rec.serviceId}` : '/book')}
                >
                  Đặt kiểu này{rec.serviceName ? ` (${rec.serviceName})` : ''}
                </button>
              </article>
            ))}
          </div>
        </div>
      )}

      {showConsent && (
        <div className={s.modalOverlay} role="dialog" aria-modal="true" aria-labelledby="consent-title">
          <div className={s.modal}>
            <h2 id="consent-title" className={s.modalTitle}>Đồng ý xử lý ảnh trên trình duyệt</h2>
            <p>
              Hệ thống sẽ sử dụng camera hoặc ảnh bạn chọn để đo tỉ lệ dáng mặt hoàn toàn offline bằng MediaPipe. Ảnh không bao giờ được gửi lên máy chủ hay lưu lại.
            </p>
            <div className={s.btnRow}>
              <button
                type="button"
                className={ui.btnPrimary}
                onClick={() => {
                  setConsented(true);
                  setShowConsent(false);
                }}
              >
                Đồng ý &amp; tiếp tục
              </button>
              <button type="button" className={ui.btnSecondary} onClick={() => setShowConsent(false)}>
                Từ chối
              </button>
            </div>
          </div>
        </div>
      )}
    </section>
  );
}
