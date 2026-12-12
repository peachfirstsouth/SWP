import { FormEvent, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getAdminCategories, getAdminProducts, upsertAdminProduct } from '../../api/admin.api';
import { uploadImage } from '../../api/content.api';
import { getErrorMessage } from '../../api/client';
import type { AdminProduct } from '../../types/admin';
import { Pagination } from '../../components/Pagination';
import { AdminModal } from './AdminModal';
import styles from './AdminPages.module.css';

const ADMIN_PROD_PAGE_SIZE = 8;

function generateAutoSku(): string {
  const d = new Date();
  const ymd = `${d.getFullYear()}${String(d.getMonth() + 1).padStart(2, '0')}${String(d.getDate()).padStart(2, '0')}`;
  const rand = Math.random().toString(36).slice(2, 6).toUpperCase();
  return `PRD-${ymd}-${rand}`;
}

export function AdminProductsPage({ embedded = false }: { embedded?: boolean }) {
  const qc = useQueryClient();
  const catsQ = useQuery({ queryKey: ['admin', 'categories'], queryFn: getAdminCategories });
  const prodsQ = useQuery({ queryKey: ['admin', 'products'], queryFn: getAdminProducts });

  const [search, setSearch] = useState('');
  const [catFilter, setCatFilter] = useState('');
  const [tagFilter, setTagFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState('');
  const [page, setPage] = useState(1);

  const [modalOpen, setModalOpen] = useState(false);
  const [id, setId] = useState<number | null>(null);
  const [categoryId, setCategoryId] = useState<string>('');
  const [sku, setSku] = useState('');
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [imageUrl, setImageUrl] = useState('');
  const [unitPrice, setUnitPrice] = useState(150000);
  const [costPrice, setCostPrice] = useState(60000);
  const [requiresAge18, setRequiresAge18] = useState(false);
  const [isPreorderable, setIsPreorderable] = useState(false);
  const [isActive, setIsActive] = useState(true);

  const mut = useMutation({
    mutationFn: upsertAdminProduct,
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'products'] });
      closeModal();
    },
  });

  const uploadMut = useMutation({
    mutationFn: uploadImage,
    onSuccess: (url) => setImageUrl(url),
  });

  const prodCats = (catsQ.data ?? []).filter((c) => c.type === 'PRODUCT');
  const products = prodsQ.data ?? [];

  const filteredProducts = useMemo(() => {
    const q = search.trim().toLowerCase();
    return products.filter((p) => {
      if (q && !p.name.toLowerCase().includes(q) && !p.sku.toLowerCase().includes(q)) return false;
      if (catFilter && String(p.categoryId) !== catFilter) return false;
      if (tagFilter === 'LOUNGE' && !p.isPreorderable) return false;
      if (tagFilter === 'AGE18' && !p.requiresAge18) return false;
      if (tagFilter === 'RETAIL' && (p.isPreorderable || p.requiresAge18)) return false;
      if (statusFilter === 'ACTIVE' && !p.isActive) return false;
      if (statusFilter === 'INACTIVE' && p.isActive) return false;
      return true;
    });
  }, [products, search, catFilter, tagFilter, statusFilter]);

  const totalPages = Math.max(1, Math.ceil(filteredProducts.length / ADMIN_PROD_PAGE_SIZE));
  const safePage = Math.min(page, totalPages);
  const pagedProducts = useMemo(() => {
    const start = (safePage - 1) * ADMIN_PROD_PAGE_SIZE;
    return filteredProducts.slice(start, start + ADMIN_PROD_PAGE_SIZE);
  }, [filteredProducts, safePage]);

  function closeModal() {
    setModalOpen(false);
    setId(null);
    setSku('');
    setName('');
    setDescription('');
    setImageUrl('');
    setUnitPrice(150000);
    setCostPrice(60000);
    setRequiresAge18(false);
    setIsPreorderable(false);
    setIsActive(true);
  }

  function openNew() {
    closeModal();
    setSku(generateAutoSku());
    setCategoryId(String(prodCats[0]?.categoryId ?? ''));
    setModalOpen(true);
  }

  function editProd(p: AdminProduct) {
    setId(p.productId);
    setCategoryId(String(p.categoryId));
    setSku(p.sku);
    setName(p.name);
    setDescription(p.description ?? '');
    setImageUrl(p.imageUrl ?? '');
    setUnitPrice(p.unitPrice);
    setCostPrice(p.costPrice);
    setRequiresAge18(p.requiresAge18);
    setIsPreorderable(p.isPreorderable);
    setIsActive(p.isActive);
    setModalOpen(true);
  }

  function onSubmit(e: FormEvent) {
    e.preventDefault();
    mut.mutate({
      id,
      categoryId: Number(categoryId || prodCats[0]?.categoryId),
      sku,
      name,
      description: description || null,
      imageUrl: imageUrl || null,
      unitPrice: Number(unitPrice),
      costPrice: Number(costPrice),
      requiresAge18,
      isPreorderable,
      isActive,
    });
  }

  return (
    <section>
      {!embedded && <h1>Sản phẩm &amp; Phantom Lounge</h1>}
      <div className={styles.panel}>
        <div className={styles.panelHead}>
          <h2>Danh sách Sản phẩm ({filteredProducts.length}/{products.length})</h2>
          <button type="button" className="btn btnCta btnSm" onClick={openNew}>+ Thêm sản phẩm</button>
        </div>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(170px, 1fr))', gap: 10, marginBottom: 14 }}>
          <input
            type="search"
            placeholder="Tìm SKU, tên sản phẩm..."
            value={search}
            onChange={(e) => { setSearch(e.target.value); setPage(1); }}
          />
          <select value={catFilter} onChange={(e) => { setCatFilter(e.target.value); setPage(1); }}>
            <option value="">Tất cả danh mục</option>
            {prodCats.map((c) => <option key={c.categoryId} value={c.categoryId}>{c.name}</option>)}
          </select>
          <select value={tagFilter} onChange={(e) => { setTagFilter(e.target.value); setPage(1); }}>
            <option value="">Tất cả nhãn</option>
            <option value="LOUNGE">Đặt trước Lounge</option>
            <option value="AGE18">Đồ uống 18+</option>
            <option value="RETAIL">Bán lẻ thường</option>
          </select>
          <select value={statusFilter} onChange={(e) => { setStatusFilter(e.target.value); setPage(1); }}>
            <option value="">Tất cả trạng thái</option>
            <option value="ACTIVE">Hoạt động</option>
            <option value="INACTIVE">Ngừng bán</option>
          </select>
        </div>
        <div className="tableWrap">
          <table className="table">
            <thead>
              <tr><th>SKU</th><th>Tên</th><th>Giá bán</th><th>Giá vốn</th><th>Nhãn</th><th>Trạng thái</th><th></th></tr>
            </thead>
            <tbody>
              {pagedProducts.length === 0 ? (
                <tr><td colSpan={7}>Không tìm thấy sản phẩm phù hợp.</td></tr>
              ) : (
                pagedProducts.map((p) => (
                  <tr key={p.productId}>
                    <td><code>{p.sku}</code></td>
                    <td>{p.name}</td>
                    <td className="tabular">{p.unitPrice.toLocaleString('vi-VN')}₫</td>
                    <td className="tabular">{p.costPrice.toLocaleString('vi-VN')}₫</td>
                    <td>
                      {p.isPreorderable && <span className="badge badgeWarn">Lounge</span>}{' '}
                      {p.requiresAge18 && <span className="badge badgeBad">18+</span>}
                    </td>
                    <td>
                      <span className={styles.statusCell}>
                        <span className={`${styles.statusDot} ${p.isActive ? styles.dotOn : styles.dotOff}`} />
                        <span>{p.isActive ? 'Hoạt động' : 'Ngừng bán'}</span>
                      </span>
                    </td>
                    <td><button type="button" className="btn btnSm" onClick={() => editProd(p)}>Sửa</button></td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
        <Pagination
          page={safePage}
          pageSize={ADMIN_PROD_PAGE_SIZE}
          totalItems={filteredProducts.length}
          onPageChange={setPage}
        />
      </div>

      <AdminModal
        open={modalOpen}
        title={id ? `Sửa sản phẩm #${id}` : 'Thêm sản phẩm'}
        onClose={closeModal}
      >
        <form className="formStack" onSubmit={onSubmit}>
          {(mut.isError || uploadMut.isError) && (
            <div className="alert alertBad">{getErrorMessage(mut.error ?? uploadMut.error)}</div>
          )}
          <div className="field">
            <label htmlFor="p-cat">Danh mục</label>
            <select id="p-cat" value={categoryId} onChange={(e) => setCategoryId(e.target.value)}>
              {prodCats.map((c) => <option key={c.categoryId} value={c.categoryId}>{c.name}</option>)}
            </select>
          </div>
          <div className="field">
            <label htmlFor="p-sku">Mã sản phẩm (SKU)</label>
            <input
              id="p-sku"
              className="mono"
              value={sku}
              readOnly
              aria-readonly="true"
            />
          </div>
          <div className="field">
            <label htmlFor="p-name">Tên sản phẩm / Đồ uống</label>
            <input id="p-name" value={name} onChange={(e) => setName(e.target.value)} required />
          </div>
          <div className="field">
            <label htmlFor="p-unit">Giá bán (VNĐ)</label>
            <input id="p-unit" type="number" min={0} value={unitPrice} onChange={(e) => setUnitPrice(Number(e.target.value))} required />
          </div>
          <div className="field">
            <label htmlFor="p-cost">Giá vốn</label>
            <input id="p-cost" type="number" min={0} value={costPrice} onChange={(e) => setCostPrice(Number(e.target.value))} required />
          </div>
          <div className="field">
            <label htmlFor="p-desc">Mô tả</label>
            <textarea id="p-desc" value={description} onChange={(e) => setDescription(e.target.value)} />
          </div>
          <div className="field">
            <label htmlFor="p-img">Ảnh sản phẩm</label>
            <input id="p-img" value={imageUrl} onChange={(e) => setImageUrl(e.target.value)} />
            <input type="file" accept=".jpg,.jpeg,.png,.webp" onChange={(e) => { const f = e.target.files?.[0]; if (f) uploadMut.mutate(f); }} />
          </div>
          <div className={styles.checkRow}>
            <label className={styles.checkLabel}>
              <input type="checkbox" checked={isPreorderable} onChange={(e) => setIsPreorderable(e.target.checked)} />
              Đặt trước Lounge
            </label>
            <label className={styles.checkLabel}>
              <input type="checkbox" checked={requiresAge18} onChange={(e) => setRequiresAge18(e.target.checked)} />
              Yêu cầu 18+
            </label>
            <label className={styles.checkLabel}>
              <input type="checkbox" checked={isActive} onChange={(e) => setIsActive(e.target.checked)} />
              Đang bán
            </label>
          </div>
          <div className={styles.actions}>
            <button type="button" className="btn" onClick={closeModal}>Hủy</button>
            <button type="submit" className="btn btnCta" disabled={mut.isPending}>Lưu sản phẩm</button>
          </div>
        </form>
      </AdminModal>
    </section>
  );
}
