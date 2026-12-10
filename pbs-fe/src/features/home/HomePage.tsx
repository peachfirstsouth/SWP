import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { catalogApi } from '../../api/catalog.api';
import ui from '../../layouts/Layouts.module.css';
import s from '../catalog/CatalogPages.module.css';

const vnd = (n: number) => `${n.toLocaleString('vi-VN')}₫`;

export function HomePage() {
  const branchesQ = useQuery({ queryKey: ['public-branches'], queryFn: catalogApi.getBranches });
  const servicesQ = useQuery({ queryKey: ['public-services'], queryFn: catalogApi.getServices });
  const featured = (servicesQ.data ?? []).flatMap((c) => c.services).slice(0, 6);

  return (
    <section>
      <div className={s.hero}>
        <p className={s.eyebrow}>Phantom Barber Shop — The Dark Room</p>
        <h1 className={s.heroTitle}>Cắt chuẩn lưới 20 phút, giữ trọn phong thái.</h1>
        <p className={ui.pageLead}>
          Hệ thống tiệm tóc nam cổ điển với thợ lành nghề, không gian trầm ấm và tư vấn kiểu tóc AI offline ngay trên trình duyệt.
        </p>
        <div className={s.actions}>
          <Link to="/services" className={ui.btnPrimary}>Xem bảng giá dịch vụ</Link>
          <Link to="/styles" className={ui.btnSecondary}>Quét mặt gợi ý kiểu tóc</Link>
          <Link to="/shop" className={ui.btnSecondary}>Sản phẩm tại tiệm</Link>
        </div>
      </div>

      <div className={s.section}>
        <div className={s.sectionHead}>
          <h2 className={s.sectionTitle}>Bảng giá tiêu biểu</h2>
          <Link to="/services" className={s.textLink}>Xem toàn bộ bảng giá</Link>
        </div>
        {servicesQ.isLoading && <p className={s.muted}>Đang tải danh mục dịch vụ...</p>}
        <div className={s.tariffList}>
          {featured.map((item) => (
            <div key={item.serviceId} className={s.tariffRow}>
              <div>
                <h3 className={s.itemTitle}>{item.name}</h3>
                {item.description && <p className={s.muted}>{item.description}</p>}
              </div>
              <div className={s.tariffMeta}>
                <span className={s.num}>{item.durationMinutes} phút</span>
                <span className={s.price}>{vnd(item.price)}</span>
              </div>
            </div>
          ))}
        </div>
      </div>

      <div className={s.section}>
        <div className={s.sectionHead}>
          <h2 className={s.sectionTitle}>Hệ thống chi nhánh</h2>
          <Link to="/branches" className={s.textLink}>Chi tiết &amp; đội ngũ thợ</Link>
        </div>
        <div className={s.gridTwo}>
          {(branchesQ.data ?? []).map((b) => (
            <article key={b.branchId} className={s.panel}>
              <h3 className={s.itemTitle}>{b.name}</h3>
              <p className={s.muted}>{b.address}</p>
              <p className={s.num}>Giờ mở cửa: {b.openTime} – {b.closeTime} · ĐT: {b.phone}</p>
            </article>
          ))}
        </div>
      </div>
    </section>
  );
}

export function PlaceholderPage({ title }: { title: string }) {
  return (
    <section>
      <h1 className={ui.pageTitle}>{title}</h1>
      <p className={ui.pageLead}>Màn hình này sẽ được triển khai ở các Phase tiếp theo theo lộ trình IMPLEMENTATION_PLAN.md.</p>
    </section>
  );
}
