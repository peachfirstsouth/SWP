import { ChangeEvent, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { FilesetResolver, FaceLandmarker } from '@mediapipe/tasks-vision';
import { getPublicBootstrap } from '../../api/catalog.api';
import {
  classifyFromLandmarks,
  classifyFromQuiz,
  FACE_SHAPES,
  FaceShape,
  HairTexture,
  recommendStyles,
} from './faceClassifier';
import styles from './StylesAiPage.module.css';

export function StylesAiPage() {
  const [consentOpen, setConsentOpen] = useState(false);
  const [consented, setConsented] = useState(false);
  const [mode, setMode] = useState<'ai' | 'quiz'>('ai');
  const [hair, setHair] = useState<HairTexture>('straight');
  const [faceShape, setFaceShape] = useState<FaceShape | null>(null);
  const [previewUrl, setPreviewUrl] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [scanError, setScanError] = useState<string | null>(null);

  // Plan B 3-question quiz state
  const [qLength, setQLength] = useState<'short' | 'balanced' | 'long'>('balanced');
  const [qJaw, setQJaw] = useState<'soft' | 'angular' | 'pointed'>('soft');
  const [qForehead, setQForehead] = useState<'wide' | 'even'>('even');

  const landmarkerRef = useRef<FaceLandmarker | null>(null);
  const fileInputRef = useRef<HTMLInputElement | null>(null);

  const boot = useQuery({
    queryKey: ['public', 'bootstrap'],
    queryFn: () => getPublicBootstrap(),
    staleTime: 60_000,
  });

  async function ensureLandmarker() {
    if (landmarkerRef.current) return landmarkerRef.current;
    const vision = await FilesetResolver.forVisionTasks('/mediapipe/wasm');
    const lm = await FaceLandmarker.createFromOptions(vision, {
      baseOptions: { modelAssetPath: '/mediapipe/face_landmarker.task' },
      runningMode: 'IMAGE',
      numFaces: 1,
    });
    landmarkerRef.current = lm;
    return lm;
  }

  async function analyzeImageElement(img: HTMLImageElement) {
    setBusy(true);
    setScanError(null);
    try {
      const lm = await ensureLandmarker();
      const result = lm.detect(img);
      if (!result.faceLandmarks || result.faceLandmarks.length === 0) {
        setFaceShape(null);
        setScanError('Không phát hiện được khuôn mặt rõ nét trong ảnh. Vui lòng chụp lại chính diện đủ sáng hoặc chuyển sang Chọn kiểu khuôn mặt.');
        return;
      }
      setFaceShape(classifyFromLandmarks(result.faceLandmarks[0]));
    } catch {
      setScanError('Không thể khởi chạy bộ quét AI offline trên thiết bị này. Vui lòng chuyển sang Chọn kiểu khuôn mặt.');
    } finally {
      setBusy(false);
    }
  }

  function onFileChange(e: ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;
    const objectUrl = URL.createObjectURL(file);
    setPreviewUrl(objectUrl);
    const img = new Image();
    img.onload = () => {
      void analyzeImageElement(img);
    };
    img.src = objectUrl;
  }

  function resolveServiceId(hint: string): number | undefined {
    const services = boot.data?.services ?? [];
    const match = services.find((s) => s.name.toLowerCase().includes(hint.toLowerCase()));
    return match?.serviceId ?? services[0]?.serviceId;
  }

  const recommendations = faceShape ? recommendStyles(faceShape, hair) : [];

  return (
    <section>
      <h1>Quét Mặt AI Gợi Ý Kiểu Tóc</h1>
      <p>
        Ảnh khuôn mặt của bạn được xử lý trực tiếp trên thiết bị và không lưu trữ hay gửi lên máy chủ.
      </p>

      <div className={styles.layout}>
        <div className={styles.panel}>
          <div className={styles.btnRow}>
            <button
              type="button"
              className={mode === 'ai' ? 'btn btnCta btnSm' : 'btn btnSm'}
              onClick={() => {
                setMode('ai');
                if (!consented) setConsentOpen(true);
              }}
            >
              Quét mặt gợi ý kiểu tóc
            </button>
            <button
              type="button"
              className={mode === 'quiz' ? 'btn btnCta btnSm' : 'btn btnSm'}
              onClick={() => setMode('quiz')}
            >
              Chọn kiểu khuôn mặt
            </button>
          </div>

          <div className="field">
            <label htmlFor="ai-hair">Chất tóc hiện tại của bạn</label>
            <select id="ai-hair" value={hair} onChange={(e) => setHair(e.target.value as HairTexture)}>
              <option value="straight">Tóc thẳng</option>
              <option value="wavy">Tóc gợn sóng / xoăn</option>
              <option value="thick">Tóc dày, cứng</option>
              <option value="thin">Tóc mảnh, thưa</option>
            </select>
          </div>

          {mode === 'ai' ? (
            <>
              {!consented ? (
                <div className="alert">
                  Nhấn &quot;Quét mặt gợi ý kiểu tóc&quot; để xác nhận đồng ý xử lý ảnh cục bộ trên thiết bị trước khi chọn ảnh.
                </div>
              ) : (
                <>
                  <input
                    ref={fileInputRef}
                    type="file"
                    accept="image/jpeg,image/png,image/webp"
                    capture="user"
                    onChange={onFileChange}
                  />
                  {busy && <p>Đang phân tích tỉ lệ khuôn mặt cục bộ...</p>}
                  {scanError && <div className="alert alertBad">{scanError}</div>}
                  {previewUrl && <img src={previewUrl} alt="Ảnh quét mặt cục bộ" className={styles.preview} />}
                </>
              )}
            </>
          ) : (
            <div className="formStack">
              <div className="field">
                <label htmlFor="q-len">1. Chiều dài khuôn mặt so với bề ngang gò má?</label>
                <select id="q-len" value={qLength} onChange={(e) => setQLength(e.target.value as 'short' | 'balanced' | 'long')}>
                  <option value="short">Ngắn, gần bằng chiều ngang</option>
                  <option value="balanced">Cân đối</option>
                  <option value="long">Dài hơn rõ rệt</option>
                </select>
              </div>
              <div className="field">
                <label htmlFor="q-jaw">2. Đường xương hàm và cằm của bạn?</label>
                <select id="q-jaw" value={qJaw} onChange={(e) => setQJaw(e.target.value as 'soft' | 'angular' | 'pointed')}>
                  <option value="soft">Mềm mại, bo tròn</option>
                  <option value="angular">Vuông vức, góc cạnh</option>
                  <option value="pointed">Thon nhọn dần về cằm</option>
                </select>
              </div>
              <div className="field">
                <label htmlFor="q-fh">3. Tỉ lệ vùng trán so với phần hàm?</label>
                <select id="q-fh" value={qForehead} onChange={(e) => setQForehead(e.target.value as 'wide' | 'even')}>
                  <option value="even">Tương đương nhau</option>
                  <option value="wide">Trán rộng hơn phần hàm</option>
                </select>
              </div>
              <button
                type="button"
                className="btn btnCta"
                onClick={() => setFaceShape(classifyFromQuiz(qLength, qJaw, qForehead))}
              >
                Xem kết quả dáng mặt
              </button>
            </div>
          )}
        </div>

        <div className={styles.panel}>
          <h2>Kết quả &amp; Gợi ý kiểu tóc</h2>
          {!faceShape ? (
            <p>Hãy tải ảnh chính diện (hoặc chọn kiểu khuôn mặt) để nhận tối đa 3 kiểu tóc phù hợp nhất.</p>
          ) : (
            <>
              <div className="alert alertOk">
                <strong>{FACE_SHAPES[faceShape].label}</strong> — {FACE_SHAPES[faceShape].desc}
              </div>

              <div>
                <p>Đổi nếu sai dáng mặt:</p>
                <div className={styles.overrideRow}>
                  {(Object.keys(FACE_SHAPES) as FaceShape[]).map((key) => (
                    <button
                      key={key}
                      type="button"
                      className={faceShape === key ? 'btn btnCta btnSm' : 'btn btnSm'}
                      onClick={() => setFaceShape(key)}
                    >
                      {FACE_SHAPES[key].label}
                    </button>
                  ))}
                </div>
              </div>

              {recommendations.map((rec) => {
                const sid = resolveServiceId(rec.serviceHint);
                return (
                  <article key={rec.name} className={styles.recCard}>
                    <h3>{rec.name}</h3>
                    <p>{rec.reason}</p>
                    <Link to={sid ? `/book?serviceId=${sid}` : '/book'} className="btn btnCta btnSm">
                      Đặt kiểu này
                    </Link>
                  </article>
                );
              })}
            </>
          )}
        </div>
      </div>

      {consentOpen && (
        <div className={styles.modalOverlay} role="dialog" aria-modal="true">
          <div className={styles.modalBox}>
            <h2>Cam kết Quyền riêng tư</h2>
            <p>
              Tính năng Quét mặt AI xử lý <strong>trực tiếp ngay trên thiết bị của bạn</strong>. Ảnh khuôn mặt không bao giờ được gửi đi hoặc lưu trữ trên máy chủ.
            </p>
            <div className={styles.btnRow}>
              <button
                type="button"
                className="btn btnCta"
                onClick={() => {
                  setConsented(true);
                  setConsentOpen(false);
                }}
              >
                Đồng ý &amp; Tiếp tục
              </button>
              <button type="button" className="btn" onClick={() => setConsentOpen(false)}>
                Từ chối
              </button>
            </div>
          </div>
        </div>
      )}
    </section>
  );
}
