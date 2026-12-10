import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { catalogApi } from '../../api/catalog.api';
import ui from '../../layouts/Layouts.module.css';
import s from './CatalogPages.module.css';

const vnd = (n: number) => `${n.toLocaleString('vi-VN')}₫`;

export function BranchesPage() {
  const branchesQ = useQuery({ queryKey: ['public-branches'], queryFn: catalogApi.getBranches });
  const [selectedBranchId, setSelectedBranchId] = useState<number | null>(null);
  const activeBranchId = selectedBranchId ?? branchesQ.data?.[0]?.branchId ?? null;

  const barbersQ = useQuery({
    queryKey: ['public-barbers', activeBranchId],
    queryFn: () => catalogApi.getBranchBarbers(activeBranchId!),
    enabled: activeBranchId !== null,
  });

  return (
    <section>
      <h1 className={ui.pageTitle}>Chi nhánh &amp; Đội ngũ Thợ</h1>
      <p className={ui.pageLead}>
        Chọn cơ sở để xem giờ mở cửa, lịch nghỉ lễ 14 ngày tới và danh sách thợ đang làm việc.
      </p>

      {branchesQ.isLoading && <p className={s.muted}>Đang tải danh sách chi nhánh...</p>}
      <div className={s.gridTwo}>
        {(branchesQ.data ?? []).map((b) => (
          <article
            key={b.branchId}
            className={b.branchId === activeBranchId ? s.panelActive : s.panel}
            onClick={() => setSelectedBranchId(b.branchId)}
            role="button"
            tabIndex={0}
            onKeyDown={(e) => e.key === 'Enter' && setSelectedBranchId(b.branchId)}
          >
            <h2 className={s.itemTitle}>{b.name}</h2>
            <p className={s.muted}>{b.address}</p>
            <p className={s.num}>Giờ mở cửa: {b.openTime} – {b.closeTime}</p>
            <p className={s.num}>Hotline: {b.phone}</p>
            {b.upcomingClosures.length > 0 && (
              <div className={s.closureList}>
                <strong>Lịch nghỉ sắp tới:</strong>
                {b.upcomingClosures.map((c) => (
                  <div key={c.closureId}>{c.closureDate}: {c.reason}</div>
                ))}
              </div>
            )}
          </article>
        ))}
      </div>

      {activeBranchId && (
        <div className={s.section}>
          <div className={s.sectionHead}>
            <h2 className={s.sectionTitle}>Đội ngũ thợ tại cơ sở</h2>
            <Link to="/services" className={s.textLink}>Xem bảng giá dịch vụ</Link>
          </div>
          {barbersQ.isLoading && <p className={s.muted}>Đang tải danh sách thợ...</p>}
          {!barbersQ.isLoading && (barbersQ.data ?? []).length === 0 && (
            <p className={s.muted}>Chưa có thợ nào được phân công tại chi nhánh này.</p>
          )}
          <div className={s.gridThree}>
            {(barbersQ.data ?? []).map((barber) => (
              <article key={barber.barberId} className={s.barberCard}>
                <span className={s.tierBadge}>{barber.tierLevel}</span>
                <h3 className={s.itemTitle}>{barber.fullName}</h3>
                {barber.bio && <p className={s.muted}>{barber.bio}</p>}
                <p className={s.num}>Đảm nhận {barber.serviceIds.length} dịch vụ</p>
              </article>
            ))}
          </div>
        </div>
      )}
    </section>
  );
}

export function ServicesPage() {
  const servicesQ = useQuery({ queryKey: ['public-services'], queryFn: catalogApi.getServices });

  return (
    <section>
      <h1 className={ui.pageTitle}>Bảng giá Dịch vụ</h1>
      <p className={ui.pageLead}>
        Mọi dịch vụ chuẩn hóa theo bội số 20 phút, minh bạch thời lượng và giá niêm yết toàn chuỗi.
      </p>

      {servicesQ.isLoading && <p className={s.muted}>Đang tải bảng giá...</p>}
      {(servicesQ.data ?? []).map((cat) => (
        <div key={cat.categoryId} className={s.section}>
          <div className={s.sectionHead}>
            <h2 className={s.sectionTitle}>{cat.name}</h2>
            <Link to="/styles" className={s.textLink}>Chưa biết chọn kiểu? Thử AI quét mặt</Link>
          </div>
          <div className={s.tariffList}>
            {cat.services.map((svc) => (
              <div key={svc.serviceId} className={s.tariffRow}>
                <div>
                  <h3 className={s.itemTitle}>{svc.name}</h3>
                  {svc.description && <p className={s.muted}>{svc.description}</p>}
                </div>
                <div className={s.tariffMeta}>
                  <span className={s.num}>{svc.durationMinutes} phút</span>
                  <span className={s.price}>{vnd(svc.price)}</span>
                  <Link to={`/book?serviceId=${svc.serviceId}`} className={s.textLink}>Đặt lịch</Link>
                </div>
              </div>
            ))}
          </div>
        </div>
      ))}
    </section>
  );
}
