import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { getBranchBarbers, getPublicBootstrap } from '../../api/catalog.api';
import { getErrorMessage } from '../../api/client';
import styles from './CatalogPages.module.css';

function formatVnd(n: number) {
  return `${n.toLocaleString('vi-VN')}₫`;
}

function BranchBarbersPanel({ branchId }: { branchId: number }) {
  const { data, isLoading } = useQuery({
    queryKey: ['public', 'barbers', branchId],
    queryFn: () => getBranchBarbers(branchId),
    staleTime: 60_000,
  });

  if (isLoading) return <p>Đang tải danh sách thợ...</p>;
  const barbers = data ?? [];
  if (barbers.length === 0) return <p>Chưa có thợ đang làm việc.</p>;

  return (
    <div className={styles.barberList}>
      {barbers.map((b) => (
        <div key={b.barberId} className={styles.barberItem}>
          <span>{b.fullName}</span>
          <span className="badge">{b.tierLevel}</span>
        </div>
      ))}
    </div>
  );
}

export function BranchesPage() {
  const [selectedBranchId, setSelectedBranchId] = useState<number | null>(null);
  const { data, isLoading, error } = useQuery({
    queryKey: ['public', 'bootstrap'],
    queryFn: () => getPublicBootstrap(),
    staleTime: 60_000,
  });

  if (isLoading) return <p>Đang tải danh sách chi nhánh...</p>;
  if (error) return <div className="alert alertBad">{getErrorMessage(error)}</div>;

  const branches = data?.branches ?? [];

  return (
    <section className={styles.section}>
      <h1>Hệ thống Chi nhánh</h1>
      <p className={styles.lead}>Chọn chi nhánh để xem khung giờ mở cửa, lịch nghỉ lễ sắp tới và đội ngũ thợ cắt.</p>
      <div className={styles.grid}>
        {branches.map((b) => (
          <article key={b.branchId} className={styles.card}>
            <h2>{b.name}</h2>
            <p>{b.address}</p>
            <p className="tabular">Giờ mở cửa: {b.openTime} – {b.closeTime} · ĐT: {b.phone}</p>
            {b.upcomingClosures.length > 0 && (
              <div className="alert alertWarn">
                Lịch nghỉ sắp tới: {b.upcomingClosures.map((c) => `${c.closureDate} (${c.reason})`).join(', ')}
              </div>
            )}
            <button
              type="button"
              className="btn btnSm"
              onClick={() => setSelectedBranchId(selectedBranchId === b.branchId ? null : b.branchId)}
            >
              {selectedBranchId === b.branchId ? 'Ẩn đội ngũ thợ' : 'Xem đội ngũ thợ'}
            </button>
            {selectedBranchId === b.branchId && <BranchBarbersPanel branchId={b.branchId} />}
          </article>
        ))}
      </div>
    </section>
  );
}

export function ServicesPage() {
  const { data, isLoading, error } = useQuery({
    queryKey: ['public', 'bootstrap'],
    queryFn: () => getPublicBootstrap(),
    staleTime: 60_000,
  });

  if (isLoading) return <p>Đang tải bảng dịch vụ...</p>;
  if (error) return <div className="alert alertBad">{getErrorMessage(error)}</div>;

  const categories = (data?.categories ?? []).filter((c) => c.type === 'SERVICE');
  const services = data?.services ?? [];

  return (
    <section className={styles.section}>
      <h1>Bảng Dịch vụ</h1>
      <p className={styles.lead}>Toàn bộ dịch vụ chuẩn hóa theo lưới 20 phút. Dịch vụ hóa chất hiển thị nhãn cảnh báo an toàn.</p>

      {categories.map((cat) => {
        const items = services.filter((s) => s.categoryId === cat.categoryId);
        if (items.length === 0) return null;
        return (
          <div key={cat.categoryId}>
            <h2 className={styles.catHead}>{cat.name}</h2>
            <div className={styles.grid}>
              {items.map((s) => (
                <article key={s.serviceId} className={styles.card}>
                  {s.imageUrl ? (
                    <img src={s.imageUrl} alt={s.name} className={styles.media} />
                  ) : (
                    <div className={styles.placeholder}>PHANTOM</div>
                  )}
                  <h3>{s.name}</h3>
                  <p>{s.description ?? 'Dịch vụ tiêu chuẩn tại Phantom Barber.'}</p>
                  {s.hasChemical && <span className="badge badgeWarn">Có sử dụng hóa chất</span>}
                  <div className={styles.priceRow}>
                    <span className="tabular">{s.durationMinutes} phút · <strong>{formatVnd(s.price)}</strong></span>
                    <Link to={`/book?serviceId=${s.serviceId}`} className="btn btnCta btnSm">Đặt ngay</Link>
                  </div>
                </article>
              ))}
            </div>
          </div>
        );
      })}
    </section>
  );
}
