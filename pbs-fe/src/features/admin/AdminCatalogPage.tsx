import { FormEvent, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  getAdminCategories,
  getAdminProducts,
  getAdminServices,
  upsertAdminService,
} from '../../api/admin.api';
import { uploadImage } from '../../api/content.api';
import { getErrorMessage } from '../../api/client';
import type { AdminService } from '../../types/admin';
import { AdminModal } from './AdminModal';
import { AdminProductsPage } from './AdminProductsPage';
import styles from './AdminPages.module.css';

export function AdminCatalogPage({ initialTab = 'services' }: { initialTab?: 'services' | 'products' }) {
  const qc = useQueryClient();
  const [activeTab, setActiveTab] = useState<'services' | 'products'>(initialTab);
  const catsQ = useQuery({ queryKey: ['admin', 'categories'], queryFn: getAdminCategories });
  const svcsQ = useQuery({ queryKey: ['admin', 'services'], queryFn: getAdminServices });
  const prodsQ = useQuery({ queryKey: ['admin', 'products'], queryFn: getAdminProducts });

  const [svcSearch, setSvcSearch] = useState('');
  const [svcCatFilter, setSvcCatFilter] = useState('');
  const [svcChemFilter, setSvcChemFilter] = useState('');
  const [svcStatusFilter, setSvcStatusFilter] = useState('');

  const [modalOpen, setModalOpen] = useState(false);
  const [svcId, setSvcId] = useState<number | null>(null);
  const [svcCatId, setSvcCatId] = useState<string>('');
  const [svcName, setSvcName] = useState('');
  const [svcDesc, setSvcDesc] = useState('');
  const [svcImg, setSvcImg] = useState('');
  const [svcDur, setSvcDur] = useState(40);
  const [svcPrice, setSvcPrice] = useState(200000);
  const [svcChem, setSvcChem] = useState(false);
  const [svcActive, setSvcActive] = useState(true);

  const svcMut = useMutation({
    mutationFn: upsertAdminService,
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'services'] });
      closeModal();
    },
  });

  const uploadMut = useMutation({
    mutationFn: uploadImage,
    onSuccess: (url) => setSvcImg(url),
  });

  const serviceCats = (catsQ.data ?? []).filter((c) => c.type === 'SERVICE');
  const services = svcsQ.data ?? [];
  const productsCount = prodsQ.data?.length ?? 0;

  const filteredServices = useMemo(() => {
    const q = svcSearch.trim().toLowerCase();
    return services.filter((s) => {
      if (q && !s.name.toLowerCase().includes(q) && !(s.description ?? '').toLowerCase().includes(q)) return false;
      if (svcCatFilter && String(s.categoryId) !== svcCatFilter) return false;
      if (svcChemFilter === 'YES' && !s.hasChemical) return false;
      if (svcChemFilter === 'NO' && s.hasChemical) return false;
      if (svcStatusFilter === 'ACTIVE' && !s.isActive) return false;
      if (svcStatusFilter === 'INACTIVE' && s.isActive) return false;
      return true;
    });
  }, [services, svcSearch, svcCatFilter, svcChemFilter, svcStatusFilter]);

  function closeModal() {
    setModalOpen(false);
    setSvcId(null);
    setSvcName('');
    setSvcDesc('');
    setSvcImg('');
    setSvcDur(40);
    setSvcPrice(200000);
    setSvcChem(false);
    setSvcActive(true);
  }

  function openNew() {
    closeModal();
    setSvcCatId(String(serviceCats[0]?.categoryId ?? ''));
    setModalOpen(true);
  }

  function editSvc(s: AdminService) {
    setSvcId(s.serviceId);
    setSvcCatId(String(s.categoryId));
    setSvcName(s.name);
    setSvcDesc(s.description ?? '');
    setSvcImg(s.imageUrl ?? '');
    setSvcDur(s.durationMinutes);
    setSvcPrice(s.price);
    setSvcChem(s.hasChemical);
    setSvcActive(s.isActive);
    setModalOpen(true);
  }

  function onSaveSvc(e: FormEvent) {
    e.preventDefault();
    svcMut.mutate({
      id: svcId,
      categoryId: Number(svcCatId || serviceCats[0]?.categoryId),
      name: svcName,
      description: svcDesc || null,
      imageUrl: svcImg || null,
      durationMinutes: Number(svcDur),
      price: Number(svcPrice),
      hasChemical: svcChem,
      isActive: svcActive,
    });
  }

  return (
    <section>
      <h1>Dịch vụ &amp; Sản phẩm</h1>
      <div className={styles.tabs} role="tablist">
        <button
          type="button"
          role="tab"
          aria-selected={activeTab === 'services'}
          className={activeTab === 'services' ? `${styles.tab} ${styles.tabActive}` : styles.tab}
          onClick={() => setActiveTab('services')}
        >
          Dịch vụ ({services.length})
        </button>
        <button
          type="button"
          role="tab"
          aria-selected={activeTab === 'products'}
          className={activeTab === 'products' ? `${styles.tab} ${styles.tabActive}` : styles.tab}
          onClick={() => setActiveTab('products')}
        >
          Sản phẩm &amp; Lounge ({productsCount})
        </button>
      </div>

      {activeTab === 'services' && (
        <div className={styles.panel}>
          <div className={styles.panelHead}>
            <h2>Danh sách Dịch vụ ({filteredServices.length}/{services.length})</h2>
            <button type="button" className="btn btnCta btnSm" onClick={openNew}>+ Thêm dịch vụ</button>
          </div>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(170px, 1fr))', gap: 10, marginBottom: 14 }}>
            <input
              type="search"
              placeholder="Tìm tên dịch vụ..."
              value={svcSearch}
              onChange={(e) => setSvcSearch(e.target.value)}
            />
            <select value={svcCatFilter} onChange={(e) => setSvcCatFilter(e.target.value)}>
              <option value="">Tất cả danh mục</option>
              {serviceCats.map((c) => <option key={c.categoryId} value={c.categoryId}>{c.name}</option>)}
            </select>
            <select value={svcChemFilter} onChange={(e) => setSvcChemFilter(e.target.value)}>
              <option value="">Hóa chất: Tất cả</option>
              <option value="YES">Có hóa chất</option>
              <option value="NO">Không hóa chất</option>
            </select>
            <select value={svcStatusFilter} onChange={(e) => setSvcStatusFilter(e.target.value)}>
              <option value="">Tất cả trạng thái</option>
              <option value="ACTIVE">Hoạt động</option>
              <option value="INACTIVE">Ngừng phục vụ</option>
            </select>
          </div>
          <div className="tableWrap">
            <table className="table">
              <thead>
                <tr><th>Tên</th><th>Phút</th><th>Giá</th><th>Hóa chất</th><th>Trạng thái</th><th></th></tr>
              </thead>
              <tbody>
                {filteredServices.length === 0 ? (
                  <tr><td colSpan={6}>Không tìm thấy dịch vụ phù hợp.</td></tr>
                ) : (
                  filteredServices.map((s) => (
                    <tr key={s.serviceId}>
                      <td>{s.name}</td>
                      <td className="tabular">{s.durationMinutes}</td>
                      <td className="tabular">{s.price.toLocaleString('vi-VN')}₫</td>
                      <td>{s.hasChemical ? <span className="badge badgeWarn">Có</span> : 'Không'}</td>
                      <td>
                        <span className={styles.statusCell}>
                          <span className={`${styles.statusDot} ${s.isActive ? styles.dotOn : styles.dotOff}`} />
                          <span>{s.isActive ? 'Hoạt động' : 'Ngừng phục vụ'}</span>
                        </span>
                      </td>
                      <td><button type="button" className="btn btnSm" onClick={() => editSvc(s)}>Sửa</button></td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {activeTab === 'products' && <AdminProductsPage embedded />}

      <AdminModal
        open={modalOpen}
        title={svcId ? `Sửa dịch vụ #${svcId}` : 'Thêm dịch vụ'}
        onClose={closeModal}
      >
        <form className="formStack" onSubmit={onSaveSvc}>
          {(svcMut.isError || uploadMut.isError) && (
            <div className="alert alertBad">{getErrorMessage(svcMut.error ?? uploadMut.error)}</div>
          )}
          <div className="field">
            <label htmlFor="s-cat">Danh mục dịch vụ</label>
            <select id="s-cat" value={svcCatId} onChange={(e) => setSvcCatId(e.target.value)}>
              {serviceCats.map((c) => <option key={c.categoryId} value={c.categoryId}>{c.name}</option>)}
            </select>
          </div>
          <div className="field">
            <label htmlFor="s-name">Tên dịch vụ</label>
            <input id="s-name" value={svcName} onChange={(e) => setSvcName(e.target.value)} required />
          </div>
          <div className="field">
            <label htmlFor="s-dur">Thời lượng (phút, bội số 20)</label>
            <input id="s-dur" type="number" step={20} min={20} value={svcDur} onChange={(e) => setSvcDur(Number(e.target.value))} required />
          </div>
          <div className="field">
            <label htmlFor="s-price">Giá (VNĐ)</label>
            <input id="s-price" type="number" min={0} value={svcPrice} onChange={(e) => setSvcPrice(Number(e.target.value))} required />
          </div>
          <div className="field">
            <label htmlFor="s-desc">Mô tả</label>
            <textarea id="s-desc" value={svcDesc} onChange={(e) => setSvcDesc(e.target.value)} />
          </div>
          <div className="field">
            <label htmlFor="s-img">Ảnh dịch vụ</label>
            <input id="s-img" value={svcImg} onChange={(e) => setSvcImg(e.target.value)} />
            <input type="file" accept=".jpg,.jpeg,.png,.webp" onChange={(e) => { const f = e.target.files?.[0]; if (f) uploadMut.mutate(f); }} />
          </div>
          <div className={styles.checkRow}>
            <label className={styles.checkLabel}>
              <input type="checkbox" checked={svcChem} onChange={(e) => setSvcChem(e.target.checked)} />
              Có sử dụng hóa chất
            </label>
            <label className={styles.checkLabel}>
              <input type="checkbox" checked={svcActive} onChange={(e) => setSvcActive(e.target.checked)} />
              Đang mở
            </label>
          </div>
          <div className={styles.actions}>
            <button type="button" className="btn" onClick={closeModal}>Hủy</button>
            <button type="submit" className="btn btnCta" disabled={svcMut.isPending}>Lưu dịch vụ</button>
          </div>
        </form>
      </AdminModal>
    </section>
  );
}
