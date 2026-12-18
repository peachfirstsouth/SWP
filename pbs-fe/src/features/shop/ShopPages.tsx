import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { getPublicBootstrap, getPublicProductDetail, getPublicProducts, type ProductSort } from '../../api/catalog.api';
import { getErrorMessage } from '../../api/client';
import { Pagination } from '../../components/Pagination';
import styles from './ShopPages.module.css';

const SHOP_PAGE_SIZE = 8;

function formatVnd(n: number) {
  return `${n.toLocaleString('vi-VN')}₫`;
}

export function ShopListPage() {
  const [branchId, setBranchId] = useState<string>('');
  const [categoryId, setCategoryId] = useState<string>('');
  const [q, setQ] = useState('');
  const [preorderOnly, setPreorderOnly] = useState(false);
  const [sort, setSort] = useState<ProductSort>('');
  const [page, setPage] = useState(1);

  const boot = useQuery({
    queryKey: ['public', 'bootstrap'],
    queryFn: () => getPublicBootstrap(),
    staleTime: 60_000,
  });

  const prod = useQuery({
    queryKey: ['public', 'products', branchId, categoryId, q, preorderOnly, sort, page],
    queryFn: () =>
      getPublicProducts({
        branchId: branchId ? Number(branchId) : undefined,
        categoryId: categoryId ? Number(categoryId) : undefined,
        q: q.trim() || undefined,
        preorderable: preorderOnly ? true : undefined,
        sort: sort || undefined,
        page,
        pageSize: SHOP_PAGE_SIZE,
      }),
  });

  const branches = boot.data?.branches ?? [];
  const categories = (boot.data?.categories ?? []).filter((c) => c.type === 'PRODUCT');
  const items = prod.data?.items ?? [];
  const total = prod.data?.meta?.total ?? items.length;

  return (
    <section>
      <h1>Shop &amp; Phantom Lounge</h1>
      <p>Trưng bày sản phẩm grooming và đồ uống Lounge kèm tồn kho thực tế tại từng chi nhánh (mua trực tiếp tại quầy hoặc đặt kèm lịch cắt).</p>

      <div className={styles.filters}>
        <div className="field">
          <label htmlFor="shop-q">Tìm kiếm</label>
          <input
            id="shop-q"
            placeholder="Tên sản phẩm / SKU..."
            value={q}
            onChange={(e) => { setQ(e.target.value); setPage(1); }}
          />
        </div>
        <div className="field">
          <label htmlFor="shop-cat">Danh mục</label>
          <select
            id="shop-cat"
            value={categoryId}
            onChange={(e) => { setCategoryId(e.target.value); setPage(1); }}
          >
            <option value="">Tất cả danh mục</option>
            {categories.map((c) => (
              <option key={c.categoryId} value={c.categoryId}>{c.name}</option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="shop-br">Tồn kho chi nhánh</label>
          <select
            id="shop-br"
            value={branchId}
            onChange={(e) => { setBranchId(e.target.value); setPage(1); }}
          >
            <option value="">Toàn chuỗi</option>
            {branches.map((b) => (
              <option key={b.branchId} value={b.branchId}>{b.name}</option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="shop-sort">Sắp xếp</label>
          <select
            id="shop-sort"
            value={sort}
            onChange={(e) => { setSort(e.target.value as ProductSort); setPage(1); }}
          >
            <option value="">Mặc định</option>
            <option value="bestseller">Bán chạy nhất</option>
            <option value="price_asc">Giá thấp → cao</option>
            <option value="price_desc">Giá cao → thấp</option>
          </select>
        </div>
        <label className={styles.checkLabel}>
          <input
            type="checkbox"
            checked={preorderOnly}
            onChange={(e) => { setPreorderOnly(e.target.checked); setPage(1); }}
          />
          Chỉ đồ uống Lounge đặt trước còn hàng
        </label>
      </div>

      {prod.isError && <div className="alert alertBad">{getErrorMessage(prod.error)}</div>}
      {prod.isLoading && <p>Đang tải danh sách sản phẩm...</p>}

      <div className={styles.grid}>
        {items.map((p) => (
          <article key={p.productId} className={styles.card}>
            {p.imageUrl ? (
              <img src={p.imageUrl} alt={p.name} className={styles.media} />
            ) : (
              <div className={styles.placeholder}>LOUNGE</div>
            )}
            <h3>{p.name}</h3>
            <div className={styles.badges}>
              <span className="badge">{p.categoryName}</span>
              {p.requiresAge18 && <span className="badge badgeBad">18+</span>}
              {p.isPreorderable && <span className="badge badgeWarn">Đặt trước Lounge</span>}
              <span className={p.inStock ? 'badge badgeOk' : 'badge badgeBad'}>
                {p.inStock ? `Còn ${p.totalStockQuantity}` : 'Hết hàng'}
              </span>
              {(p.soldCount ?? 0) > 0 && (
                <span className="badge">Đã bán {p.soldCount}</span>
              )}
            </div>
            <div className={styles.cardFoot}>
              <span className="tabular"><strong>{formatVnd(p.unitPrice)}</strong></span>
              <Link to={`/shop/${p.productId}`} className="btn btnSm">Xem tồn</Link>
            </div>
          </article>
        ))}
      </div>

      <Pagination
        page={page}
        pageSize={SHOP_PAGE_SIZE}
        totalItems={total}
        onPageChange={(next) => {
          setPage(next);
          window.scrollTo({ top: 0, behavior: 'smooth' });
        }}
      />
    </section>
  );
}

export function ShopDetailPage() {
  const { id } = useParams();
  const productId = Number(id);
  const { data, isLoading, error } = useQuery({
    queryKey: ['public', 'product', productId],
    queryFn: () => getPublicProductDetail(productId),
    enabled: Number.isFinite(productId) && productId > 0,
  });

  if (isLoading) return <p>Đang tải chi tiết sản phẩm...</p>;
  if (error || !data) return <div className="alert alertBad">{getErrorMessage(error)}</div>;

  return (
    <section>
      <p><Link to="/shop">← Quay lại Shop &amp; Lounge</Link></p>
      <div className={styles.detailBox}>
        {data.imageUrl ? (
          <img src={data.imageUrl} alt={data.name} className={styles.media} />
        ) : (
          <div className={styles.placeholder}>LOUNGE</div>
        )}
        <div>
          <div className={styles.badges}>
            <span className="badge">{data.sku}</span>
            {data.requiresAge18 && <span className="badge badgeBad">Đồ uống có cồn 18+</span>}
            {data.isPreorderable && <span className="badge badgeWarn">Hỗ trợ đặt trước cùng lịch cắt</span>}
          </div>
          <h1>{data.name}</h1>
          <p className={`tabular ${styles.detailPrice}`}><strong>{formatVnd(data.unitPrice)}</strong></p>
          <p>{data.description}</p>
          <h3>Tồn kho hiện tại theo chi nhánh</h3>
          <div className="tableWrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Chi nhánh</th>
                  <th className="num">Số lượng tồn</th>
                </tr>
              </thead>
              <tbody>
                {data.branchStocks.map((s) => (
                  <tr key={s.branchId}>
                    <td>{s.branchName}</td>
                    <td className="num">{s.stockQuantity}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      </div>
    </section>
  );
}
