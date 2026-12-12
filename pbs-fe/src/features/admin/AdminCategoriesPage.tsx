import { FormEvent, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getAdminCategories, upsertAdminCategory } from '../../api/admin.api';
import { getErrorMessage } from '../../api/client';
import type { AdminCategory } from '../../types/admin';
import { AdminModal } from './AdminModal';
import styles from './AdminPages.module.css';

export function AdminCategoriesPage() {
  const qc = useQueryClient();
  const catsQ = useQuery({ queryKey: ['admin', 'categories'], queryFn: getAdminCategories });

  const [modalOpen, setModalOpen] = useState(false);
  const [catId, setCatId] = useState<number | null>(null);
  const [catType, setCatType] = useState<'SERVICE' | 'PRODUCT'>('SERVICE');
  const [catName, setCatName] = useState('');
  const [catOrder, setCatOrder] = useState(0);
  const [catActive, setCatActive] = useState(true);

  const catMut = useMutation({
    mutationFn: upsertAdminCategory,
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'categories'] });
      closeModal();
    },
  });

  function closeModal() {
    setModalOpen(false);
    setCatId(null);
    setCatType('SERVICE');
    setCatName('');
    setCatOrder(0);
    setCatActive(true);
  }

  function openNew() {
    closeModal();
    setModalOpen(true);
  }

  function editCat(c: AdminCategory) {
    setCatId(c.categoryId);
    setCatType(c.type);
    setCatName(c.name);
    setCatOrder(c.displayOrder);
    setCatActive(c.isActive);
    setModalOpen(true);
  }

  function onSaveCat(e: FormEvent) {
    e.preventDefault();
    catMut.mutate({ id: catId, type: catType, name: catName, displayOrder: Number(catOrder), isActive: catActive });
  }

  const categories = catsQ.data ?? [];

  return (
    <section>
      <h1>Quản lý Danh mục</h1>
      <div className={styles.panel}>
        <div className={styles.panelHead}>
          <h2>Danh sách Danh mục ({categories.length})</h2>
          <button type="button" className="btn btnCta btnSm" onClick={openNew}>+ Thêm danh mục</button>
        </div>
        <div className="tableWrap">
          <table className="table">
            <thead>
              <tr><th>Loại</th><th>Tên danh mục</th><th>Thứ tự</th><th>Trạng thái</th><th></th></tr>
            </thead>
            <tbody>
              {categories.map((c) => (
                <tr key={c.categoryId}>
                  <td><span className="badge">{c.type}</span></td>
                  <td>{c.name}</td>
                  <td className="tabular">{c.displayOrder}</td>
                  <td><span className={c.isActive ? 'badge badgeOk' : 'badge badgeBad'}>{c.isActive ? 'Hiện' : 'Ẩn'}</span></td>
                  <td><button type="button" className="btn btnSm" onClick={() => editCat(c)}>Sửa</button></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      <AdminModal
        open={modalOpen}
        title={catId ? `Sửa danh mục #${catId}` : 'Thêm danh mục'}
        onClose={closeModal}
      >
        <form className="formStack" onSubmit={onSaveCat}>
          {catMut.isError && <div className="alert alertBad">{getErrorMessage(catMut.error)}</div>}
          <div className="field">
            <label htmlFor="c-type">Loại danh mục</label>
            <select id="c-type" value={catType} onChange={(e) => setCatType(e.target.value as 'SERVICE' | 'PRODUCT')}>
              <option value="SERVICE">SERVICE (Dịch vụ)</option>
              <option value="PRODUCT">PRODUCT (Sản phẩm &amp; Lounge)</option>
            </select>
          </div>
          <div className="field">
            <label htmlFor="c-name">Tên danh mục</label>
            <input id="c-name" value={catName} onChange={(e) => setCatName(e.target.value)} required />
          </div>
          <div className="field">
            <label htmlFor="c-ord">Thứ tự hiển thị</label>
            <input id="c-ord" type="number" value={catOrder} onChange={(e) => setCatOrder(Number(e.target.value))} />
          </div>
          <label className={styles.checkLabel}>
            <input type="checkbox" checked={catActive} onChange={(e) => setCatActive(e.target.checked)} />
            Đang hiển thị
          </label>
          <div className={styles.actions}>
            <button type="button" className="btn" onClick={closeModal}>Hủy</button>
            <button type="submit" className="btn btnCta" disabled={catMut.isPending}>Lưu danh mục</button>
          </div>
        </form>
      </AdminModal>
    </section>
  );
}
