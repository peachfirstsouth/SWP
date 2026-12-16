import { FormEvent, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { X } from 'lucide-react';
import { getInventoryStocks } from '../../api/inventory.api';
import { checkPayosOrderStatus, createPayment } from '../../api/payments.api';
import { getErrorMessage } from '../../api/client';
import type { CreatePaymentResponse } from '../../types/payments';
import { Pagination } from '../../components/Pagination';
import styles from './PosPage.module.css';

const POS_PAGE_SIZE = 8;

function formatVnd(v: number) {
  return `${v.toLocaleString('vi-VN')}₫`;
}

export function PosPage() {
  const qc = useQueryClient();
  const stocksQ = useQuery({ queryKey: ['inventory-stocks'], queryFn: () => getInventoryStocks() });

  const [query, setQuery] = useState('');
  const [page, setPage] = useState(1);
  const [cart, setCart] = useState<Record<number, number>>({});
  const [payosPending, setPayosPending] = useState<CreatePaymentResponse | null>(null);
  const [msg, setMsg] = useState<string | null>(null);
  const [err, setErr] = useState<string | null>(null);

  const stocks = useMemo(() => stocksQ.data ?? [], [stocksQ.data]);
  const stockMap = useMemo(() => new Map(stocks.map((s) => [s.productId, s])), [stocks]);

  const filteredStocks = useMemo(() => {
    const q = query.trim().toLowerCase();
    if (!q) return stocks;
    return stocks.filter(
      (s) => s.sku.toLowerCase().includes(q) || s.productName.toLowerCase().includes(q),
    );
  }, [stocks, query]);

  const totalPages = Math.max(1, Math.ceil(filteredStocks.length / POS_PAGE_SIZE));
  const safePage = Math.min(page, totalPages);
  const pagedStocks = useMemo(() => {
    const start = (safePage - 1) * POS_PAGE_SIZE;
    return filteredStocks.slice(start, start + POS_PAGE_SIZE);
  }, [filteredStocks, safePage]);

  const cartLines = useMemo(
    () =>
      Object.entries(cart)
        .map(([pid, qty]) => ({ item: stockMap.get(Number(pid)), qty }))
        .filter((x): x is { item: NonNullable<typeof x.item>; qty: number } => !!x.item && x.qty > 0),
    [cart, stockMap],
  );

  const subtotal = cartLines.reduce((sum, l) => sum + l.item.unitPrice * l.qty, 0);

  const setQty = (productId: number, delta: number, maxStock: number) => {
    setCart((prev) => {
      const next = Math.max(0, Math.min(maxStock, (prev[productId] ?? 0) + delta));
      if (next === 0) {
        const copy = { ...prev };
        delete copy[productId];
        return copy;
      }
      return { ...prev, [productId]: next };
    });
  };

  const handleSearchEnter = (e: FormEvent) => {
    e.preventDefault();
    const firstAvail = filteredStocks.find((s) => s.stockQuantity > (cart[s.productId] ?? 0));
    if (firstAvail) {
      setQty(firstAvail.productId, 1, firstAvail.stockQuantity);
      setQuery('');
    }
  };

  const payMut = useMutation({
    mutationFn: (method: 'CASH' | 'PAYOS') =>
      createPayment({
        purpose: 'POS',
        method,
        items: cartLines.map((l) => ({ productId: l.item.productId, quantity: l.qty })),
      }),
    onSuccess: (res) => {
      setErr(null);
      if (res.method === 'CASH') {
        setCart({});
        setMsg(`Đã bán lẻ POS thành công (${res.orderCode} — ${formatVnd(res.amount)}).`);
        void qc.invalidateQueries({ queryKey: ['inventory-stocks'] });
      } else {
        setPayosPending(res);
      }
    },
    onError: (e) => setErr(getErrorMessage(e)),
  });

  const pollMut = useMutation({
    mutationFn: (code: number) => checkPayosOrderStatus(code),
    onSuccess: (st) => {
      if (st.status === 'PAID') {
        setPayosPending(null);
        setCart({});
        setMsg(`PayOS đã xác nhận đơn POS #${st.orderCode}.`);
        void qc.invalidateQueries({ queryKey: ['inventory-stocks'] });
      } else {
        setErr(`Trạng thái PayOS: ${st.status}.`);
      }
    },
    onError: (e) => setErr(getErrorMessage(e)),
  });

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div>
          <p className={styles.kicker}>RETAIL POS · PAY-01</p>
          <h1>Bán lẻ tại quầy (POS)</h1>
        </div>
        {msg && <span className={styles.okText}>{msg}</span>}
      </header>

      <div className={styles.split}>
        {/* Left: Search & Scrollable Product Catalog */}
        <section className={styles.leftPane}>
          <form className={styles.searchBar} onSubmit={handleSearchEnter}>
            <input
              type="text"
              className={styles.searchInput}
              placeholder="Tìm mã SKU hoặc tên sản phẩm (Enter để thêm nhanh)..."
              value={query}
              onChange={(e) => { setQuery(e.target.value); setPage(1); }}
            />
            {query && (
              <button type="button" className="btn btnSm" aria-label="Xóa tìm kiếm" onClick={() => { setQuery(''); setPage(1); }}>
                <X size={14} />
              </button>
            )}
          </form>

          <div className={styles.scrollArea}>
            {pagedStocks.length === 0 ? (
              <p className={styles.muted}>Không tìm thấy sản phẩm phù hợp.</p>
            ) : (
              pagedStocks.map((s) => {
                const qty = cart[s.productId] ?? 0;
                return (
                  <div key={s.productId} className={qty > 0 ? `${styles.prodRow} ${styles.prodRowPicked}` : styles.prodRow}>
                    <div className={styles.prodInfo}>
                      <span className={styles.prodName}>
                        {s.productName}{s.requiresAge18 ? ' (18+)' : ''}
                      </span>
                      <span className={styles.prodMeta}>
                        <code>{s.sku}</code> · Tồn: <strong>{s.stockQuantity}</strong>
                      </span>
                    </div>
                    <div className={styles.prodRight}>
                      <strong className={styles.price}>{formatVnd(s.unitPrice)}</strong>
                      <button
                        type="button"
                        className="btn btnCta btnSm"
                        disabled={qty >= s.stockQuantity}
                        onClick={() => setQty(s.productId, 1, s.stockQuantity)}
                      >
                        + Thêm
                      </button>
                    </div>
                  </div>
                );
              })
            )}
          </div>
          <Pagination
            page={safePage}
            pageSize={POS_PAGE_SIZE}
            totalItems={filteredStocks.length}
            onPageChange={setPage}
          />
        </section>

        {/* Right: Scrollable Cart + Fixed Checkout */}
        <aside className={styles.rightPane}>
          <div className={styles.searchBar}>
            <strong>Giỏ hàng POS ({cartLines.reduce((a, l) => a + l.qty, 0)} món)</strong>
            {cartLines.length > 0 && (
              <button type="button" className="btn btnSm" onClick={() => setCart({})}>Xóa giỏ</button>
            )}
          </div>

          <div className={styles.scrollArea}>
            {cartLines.length === 0 ? (
              <p className={styles.muted}>Chọn hoặc tìm sản phẩm bên trái để thêm vào giỏ.</p>
            ) : (
              cartLines.map(({ item, qty }) => (
                <div key={item.productId} className={styles.cartItem}>
                  <div className={styles.prodInfo}>
                    <span className={styles.prodName}>{item.productName}</span>
                    <span className={styles.prodMeta}>
                      {formatVnd(item.unitPrice)} × {qty} = <strong>{formatVnd(item.unitPrice * qty)}</strong>
                    </span>
                  </div>
                  <div className={styles.qtyGroup}>
                    <button type="button" className={styles.qtyBtn} onClick={() => setQty(item.productId, -1, item.stockQuantity)}>−</button>
                    <strong>{qty}</strong>
                    <button type="button" className={styles.qtyBtn} disabled={qty >= item.stockQuantity} onClick={() => setQty(item.productId, 1, item.stockQuantity)}>+</button>
                  </div>
                </div>
              ))
            )}
          </div>

          <div className={styles.checkoutBox}>
            <div className={styles.totals}>
              <div className={styles.grandTotal}>
                <strong>Thành tiền</strong>
                <strong className={styles.price}>{formatVnd(subtotal)}</strong>
              </div>
            </div>

            {err && <p className={styles.errorText}>{err}</p>}

            {!payosPending ? (
              <div className={styles.payActions}>
                <button type="button" className="btn btnCta btnSm" disabled={subtotal === 0 || payMut.isPending} onClick={() => payMut.mutate('CASH')}>
                  Tiền mặt
                </button>
                <button type="button" className="btn btnSm" disabled={subtotal <= 0 || payMut.isPending} onClick={() => payMut.mutate('PAYOS')}>
                  QR PayOS (15p)
                </button>
              </div>
            ) : (
              <div className={styles.payosBox}>
                <span><strong>PayOS #{payosPending.payosOrderCode}</strong> — {formatVnd(payosPending.amount)}</span>
                <div className={styles.payActions}>
                  <button type="button" className="btn btnCta btnSm" disabled={pollMut.isPending} onClick={() => pollMut.mutate(payosPending.payosOrderCode!)}>
                    Kiểm tra PayOS
                  </button>
                  <button type="button" className="btn btnSm" onClick={() => setPayosPending(null)}>Hủy chờ</button>
                </div>
              </div>
            )}
          </div>
        </aside>
      </div>
    </div>
  );
}
