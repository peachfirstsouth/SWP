import { useMemo, useState } from 'react';
import { Check, Clock, Coffee, Flame, Minus, Plus, Scissors, Search, Wine } from 'lucide-react';
import type { PublicBarber, PublicCategory, PublicProduct, PublicService } from '../../types/catalog';
import type { ProductSort } from '../../api/catalog.api';
import { Pagination } from '../../components/Pagination';
import type { RefreshmentPick } from './useBookingPage';
import styles from './BookingPage.module.css';

const DRINK_PAGE_SIZE = 8;

const ALLERGY_PRESETS = ['PPD (thuốc nhuộm)', 'Ammonia', 'Thuốc uốn/duỗi', 'Tinh dầu/Hương liệu'];

function formatVnd(v: number) {
  return `${v.toLocaleString('vi-VN')}₫`;
}

interface ServiceCategoryScrollListProps {
  categories: PublicCategory[];
  services: PublicService[];
  selectedIds: number[];
  allowedServiceIds?: number[] | null;
  disabledLabel?: string;
  onToggle: (serviceId: number) => void;
}

export function ServiceCategoryScrollList({
  categories,
  services,
  selectedIds,
  allowedServiceIds,
  disabledLabel = 'Thợ đã chọn không làm DV này',
  onToggle,
}: ServiceCategoryScrollListProps) {
  const groups = useMemo(() => {
    const list = categories
      .map((cat) => ({
        id: cat.categoryId,
        name: cat.name,
        items: services.filter((s) => s.categoryId === cat.categoryId),
      }))
      .filter((g) => g.items.length > 0);
    return list.length > 0 ? list : [{ id: 0, name: 'Dịch vụ', items: services }];
  }, [categories, services]);

  return (
    <div className={styles.scrollGroups}>
      {groups.map((group) => (
        <div key={group.id} className={styles.scrollGroup}>
          <div className={styles.scrollGroupHead}>
            <strong className={styles.groupTitle}>{group.name}</strong>
            <span className={styles.muted}>{group.items.length} dịch vụ</span>
          </div>
          <div className={styles.serviceGrid}>
            {group.items.map((svc) => {
              const picked = selectedIds.includes(svc.serviceId);
              const unsupported = !picked && Array.isArray(allowedServiceIds) && !allowedServiceIds.includes(svc.serviceId);
              return (
                <button
                  key={svc.serviceId}
                  type="button"
                  disabled={unsupported}
                  className={picked ? `${styles.serviceCard} ${styles.cardPicked}` : styles.serviceCard}
                  onClick={() => onToggle(svc.serviceId)}
                >
                  <div className={styles.serviceMedia}>
                    {svc.imageUrl ? (
                      <img src={svc.imageUrl} alt={svc.name} className={styles.serviceImg} />
                    ) : (
                      <Scissors size={22} className={styles.serviceFallbackIcon} />
                    )}
                    {picked && (
                      <span className={styles.serviceCheckBadge} aria-label="Đã chọn">
                        <Check size={12} />
                      </span>
                    )}
                    {svc.hasChemical && <span className={styles.serviceChemTag}>Hóa chất</span>}
                    {unsupported && (
                      <span className={styles.ineligibleOverlay}>
                        {disabledLabel}
                      </span>
                    )}
                  </div>
                  <div className={styles.serviceBody}>
                    <span className={styles.cardName}>{svc.name}</span>
                    <div className={styles.serviceFoot}>
                      <span className={styles.itemSub}>
                        <Clock size={12} /> {svc.durationMinutes}p
                      </span>
                      <strong className={styles.price}>{formatVnd(svc.price)}</strong>
                    </div>
                  </div>
                </button>
              );
            })}
          </div>
        </div>
      ))}
    </div>
  );
}

interface BarberScrollPickerProps {
  barbers: PublicBarber[];
  selectedBarberId: number | null;
  requiredServiceIds: number[];
  isCustomer: boolean;
  onSelect: (barberId: number | null) => void;
}

export function BarberScrollPicker({
  barbers,
  selectedBarberId,
  requiredServiceIds,
  onSelect,
}: BarberScrollPickerProps) {
  const visibleBarbers = barbers;

  return (
    <div className={styles.scrollGroup}>
      <div className={styles.scrollGroupHead}>
        <strong className={styles.groupTitle}>Chọn thợ phục vụ</strong>
        <span className={styles.muted}>Chọn thợ để xem khung giờ trống tương ứng</span>
      </div>
      <div className={styles.hScroll}>
        <button
          type="button"
          className={selectedBarberId === null ? `${styles.barberCard} ${styles.cardPicked}` : styles.barberCard}
          onClick={() => onSelect(null)}
        >
          <div className={styles.itemMain}>
            <strong className={styles.barberName}>Tiệm sắp xếp</strong>
            <span className={styles.itemSub}>Tối ưu khung giờ</span>
          </div>
          {selectedBarberId === null && <span className={styles.pickedPill}><Check size={11} /></span>}
        </button>

        {visibleBarbers.map((barber) => {
          const ineligible = requiredServiceIds.length > 0
            && !requiredServiceIds.every((id) => barber.serviceIds.includes(id));
          const picked = selectedBarberId === barber.barberId;
          return (
            <button
              key={barber.barberId}
              type="button"
              disabled={ineligible}
              className={picked ? `${styles.barberCard} ${styles.cardPicked}` : styles.barberCard}
              onClick={() => onSelect(barber.barberId)}
            >
              <div className={styles.itemMain}>
                <strong className={styles.barberName}>{barber.fullName}</strong>
                <span className={barber.tierLevel === 'MASTER' ? styles.badgeMaster : styles.itemSub}>
                  {barber.tierLevel}
                </span>
              </div>
              {picked && <span className={styles.pickedPill}><Check size={11} /></span>}
              {ineligible && (
                <span className={styles.ineligibleOverlay}>
                  Không làm đủ DV đã chọn
                </span>
              )}
            </button>
          );
        })}
      </div>
    </div>
  );
}

interface LoungeDrinkMenuProps {
  products: PublicProduct[];
  refreshments: Record<number, RefreshmentPick>;
  onQtyChange: (productId: number, delta: number) => void;
  onNoteChange: (productId: number, note: string) => void;
  seatCount: number;
  maxCocktailsPerGuest: number;
  maxLoungeItems: number;
  totalLoungeQty: number;
  totalCocktailQty: number;
  loungeSubtotal: number;
  confirmAge18: boolean;
  onConfirmAge18: (checked: boolean) => void;
}

export function LoungeDrinkMenu({
  products,
  refreshments,
  onQtyChange,
  onNoteChange,
  seatCount,
  maxCocktailsPerGuest,
  maxLoungeItems,
  totalLoungeQty,
  totalCocktailQty,
  loungeSubtotal,
  confirmAge18,
  onConfirmAge18,
}: LoungeDrinkMenuProps) {
  const [activeCategory, setActiveCategory] = useState<string>('ALL');
  const [searchQuery, setSearchQuery] = useState('');
  const [sortBy, setSortBy] = useState<ProductSort>('');
  const [page, setPage] = useState(1);

  const categories = useMemo(() => {
    const map = new Map<string, number>();
    for (const p of products) {
      const key = p.categoryName || (p.requiresAge18 ? 'Cocktail 18+' : 'Đồ uống & Bánh');
      map.set(key, (map.get(key) ?? 0) + 1);
    }
    return Array.from(map.entries()).map(([name, count]) => ({ name, count }));
  }, [products]);

  const filteredProducts = useMemo(() => {
    const q = searchQuery.trim().toLowerCase();
    const list = products.filter((p) => {
      const cat = p.categoryName || (p.requiresAge18 ? 'Cocktail 18+' : 'Đồ uống & Bánh');
      if (activeCategory !== 'ALL' && cat !== activeCategory) return false;
      if (q) {
        const hay = `${p.name} ${p.description ?? ''} ${p.sku}`.toLowerCase();
        if (!hay.includes(q)) return false;
      }
      return true;
    });

    if (sortBy === 'bestseller') {
      return [...list].sort((a, b) => (b.soldCount ?? 0) - (a.soldCount ?? 0) || a.productId - b.productId);
    }
    if (sortBy === 'price_asc') {
      return [...list].sort((a, b) => a.unitPrice - b.unitPrice || a.productId - b.productId);
    }
    if (sortBy === 'price_desc') {
      return [...list].sort((a, b) => b.unitPrice - a.unitPrice || a.productId - b.productId);
    }
    return list;
  }, [products, activeCategory, searchQuery, sortBy]);

  const totalPages = Math.max(1, Math.ceil(filteredProducts.length / DRINK_PAGE_SIZE));
  const safePage = Math.min(page, totalPages);
  const pagedProducts = useMemo(() => {
    const start = (safePage - 1) * DRINK_PAGE_SIZE;
    return filteredProducts.slice(start, start + DRINK_PAGE_SIZE);
  }, [filteredProducts, safePage]);

  const selectedEntries = useMemo(() => {
    return products
      .filter((p) => (refreshments[p.productId]?.quantity ?? 0) > 0)
      .map((p) => ({ product: p, pick: refreshments[p.productId]! }));
  }, [products, refreshments]);

  const maxCocktails = seatCount * maxCocktailsPerGuest;

  if (products.length === 0) {
    return (
      <div className={styles.emptyBox}>
        <p className={styles.muted}>Chi nhánh hiện chưa có đồ uống Lounge mở đặt trước. Bạn có thể bấm <strong>Tiếp tục</strong> để bỏ qua bước này.</p>
      </div>
    );
  }

  return (
    <div className={styles.drinkShell}>
      <div className={styles.drinkMetaBar}>
        <span className={styles.muted}>
          Đặt trước để tiệm chuẩn bị khi bạn đến — thanh toán gộp tại quầy.
        </span>
        <div className={styles.drinkQuotaPills}>
          <span className={styles.quotaPill}>
            Đã chọn <strong>{totalLoungeQty}/{maxLoungeItems}</strong> món
          </span>
          <span className={styles.quotaPill}>
            18+: <strong>{totalCocktailQty}/{maxCocktails}</strong> ly
          </span>
        </div>
      </div>

      {/* Search & Sort Controls */}
      <div className={styles.drinkControls}>
        <div className={styles.drinkSearchWrap}>
          <Search size={15} className={styles.drinkSearchIcon} aria-hidden="true" />
          <input
            type="search"
            className={styles.drinkSearchInput}
            placeholder="Tìm đồ uống, bánh nhẹ..."
            value={searchQuery}
            onChange={(e) => { setSearchQuery(e.target.value); setPage(1); }}
            aria-label="Tìm đồ uống Lounge"
          />
        </div>
        <select
          className={styles.drinkSortSelect}
          value={sortBy}
          onChange={(e) => { setSortBy(e.target.value as ProductSort); setPage(1); }}
          aria-label="Sắp xếp đồ uống"
        >
          <option value="">Sắp xếp: Mặc định</option>
          <option value="bestseller">Bán chạy nhất</option>
          <option value="price_asc">Giá thấp → cao</option>
          <option value="price_desc">Giá cao → thấp</option>
        </select>
      </div>

      {/* Category Filter Tabs (distinct from Service horizontal scroll) */}
      <div className={styles.drinkTabs} role="tablist" aria-label="Danh mục đồ uống">
        <button
          type="button"
          role="tab"
          aria-selected={activeCategory === 'ALL'}
          className={activeCategory === 'ALL' ? `${styles.drinkTab} ${styles.drinkTabActive}` : styles.drinkTab}
          onClick={() => { setActiveCategory('ALL'); setPage(1); }}
        >
          Tất cả ({products.length})
        </button>
        {categories.map((cat) => {
          const active = activeCategory === cat.name;
          return (
            <button
              key={cat.name}
              type="button"
              role="tab"
              aria-selected={active}
              className={active ? `${styles.drinkTab} ${styles.drinkTabActive}` : styles.drinkTab}
              onClick={() => { setActiveCategory(cat.name); setPage(1); }}
            >
              {cat.name} ({cat.count})
            </button>
          );
        })}
      </div>

      {/* Editorial Menu Grid (8 items / page) */}
      {pagedProducts.length === 0 ? (
        <div className={styles.emptyBox}>
          <p className={styles.muted}>Không tìm thấy món phù hợp. Thử xóa từ khóa hoặc chọn danh mục khác.</p>
        </div>
      ) : (
        <div className={styles.drinkGrid}>
          {pagedProducts.map((prod) => {
            const pick = refreshments[prod.productId];
            const qty = pick?.quantity ?? 0;
            const canAdd =
              totalLoungeQty < maxLoungeItems
              && (!prod.requiresAge18 || totalCocktailQty < maxCocktails);

            return (
              <div
                key={prod.productId}
                className={qty > 0 ? `${styles.drinkRow} ${styles.drinkRowPicked}` : styles.drinkRow}
              >
                <div className={styles.drinkThumb} aria-hidden="true">
                  {prod.imageUrl ? (
                    <img src={prod.imageUrl} alt={prod.name} className={styles.drinkThumbImg} />
                  ) : prod.requiresAge18 ? (
                    <Wine size={20} />
                  ) : (
                    <Coffee size={20} />
                  )}
                </div>

                <div className={styles.drinkInfo}>
                  <div className={styles.drinkTitleLine}>
                    <strong className={styles.drinkName}>{prod.name}</strong>
                    <div className={styles.drinkBadges}>
                      {prod.requiresAge18 && <span className={styles.badge18}>18+</span>}
                      {(prod.soldCount ?? 0) > 0 && (
                        <span className={styles.soldTag}>
                          <Flame size={10} /> {prod.soldCount}
                        </span>
                      )}
                    </div>
                  </div>
                  {prod.description && (
                    <p className={styles.drinkDesc}>{prod.description}</p>
                  )}
                  <div className={styles.drinkFoot}>
                    <strong className={styles.price}>{formatVnd(prod.unitPrice)}</strong>
                    {qty === 0 ? (
                      <button
                        type="button"
                        className={styles.drinkAddBtn}
                        disabled={!canAdd}
                        onClick={() => onQtyChange(prod.productId, 1)}
                      >
                        <Plus size={13} /> Thêm
                      </button>
                    ) : (
                      <div className={styles.qtyGroup}>
                        <button
                          type="button"
                          className={styles.qtyBtn}
                          aria-label={`Giảm ${prod.name}`}
                          onClick={() => onQtyChange(prod.productId, -1)}
                        >
                          <Minus size={12} />
                        </button>
                        <span className={styles.qtyVal}>{qty}</span>
                        <button
                          type="button"
                          className={styles.qtyBtn}
                          aria-label={`Tăng ${prod.name}`}
                          disabled={!canAdd}
                          onClick={() => onQtyChange(prod.productId, 1)}
                        >
                          <Plus size={12} />
                        </button>
                      </div>
                    )}
                  </div>
                </div>
              </div>
            );
          })}
        </div>
      )}

      <Pagination
        page={safePage}
        pageSize={DRINK_PAGE_SIZE}
        totalItems={filteredProducts.length}
        onPageChange={setPage}
        itemLabel="món"
      />

      {/* Selected Drinks Tray with Prep Notes */}
      {selectedEntries.length > 0 && (
        <div className={styles.drinkTray}>
          <div className={styles.drinkTrayHead}>
            <strong className={styles.groupTitle}>Khay đồ uống đã chọn ({totalLoungeQty} món)</strong>
            <strong className={styles.price}>{formatVnd(loungeSubtotal)}</strong>
          </div>
          <div className={styles.drinkTrayList}>
            {selectedEntries.map(({ product, pick }) => (
              <div key={product.productId} className={styles.drinkTrayItem}>
                <div className={styles.drinkTrayRow}>
                  <span>
                    <strong>{product.name}</strong> × {pick.quantity}
                  </span>
                  <span className={styles.muted}>{formatVnd(product.unitPrice * pick.quantity)}</span>
                </div>
                <input
                  type="text"
                  className={styles.prepInput}
                  maxLength={200}
                  placeholder="Ghi chú pha chế (VD: ít đá, ít đường, phục vụ ngay khi đến)..."
                  value={pick.prepNote}
                  onChange={(e) => onNoteChange(product.productId, e.target.value)}
                />
              </div>
            ))}
          </div>
        </div>
      )}

      {totalCocktailQty > 0 && (
        <label className={styles.warnBox}>
          <input
            type="checkbox"
            checked={confirmAge18}
            onChange={(e) => onConfirmAge18(e.target.checked)}
          />
          <span>
            <strong>Xác nhận đủ 18 tuổi:</strong> Tôi xác nhận người sử dụng đồ uống có cồn đều từ 18 tuổi trở lên.
          </span>
        </label>
      )}
    </div>
  );
}

interface AllergySafetyPanelProps {
  allergyTags: string;
  onAllergyTags: (v: string) => void;
  allergyNote: string;
  onAllergyNote: (v: string) => void;
  needsChemicalAck: boolean;
  chemicalAlertAck: boolean;
  onChemicalAlertAck: (v: boolean) => void;
}

export function AllergySafetyPanel({
  allergyTags,
  onAllergyTags,
  allergyNote,
  onAllergyNote,
  needsChemicalAck,
  chemicalAlertAck,
  onChemicalAlertAck,
}: AllergySafetyPanelProps) {
  const activeTags = allergyTags
    .split(',')
    .map((s) => s.trim())
    .filter(Boolean);

  const toggleTag = (tag: string) => {
    const next = activeTags.includes(tag)
      ? activeTags.filter((t) => t !== tag)
      : [...activeTags, tag];
    onAllergyTags(next.join(', '));
  };

  return (
    <div className={styles.subBox}>
      <strong className={styles.groupTitle}>Dị ứng &amp; An toàn Hóa chất (tùy chọn)</strong>
      <div className={styles.tagRow}>
        {ALLERGY_PRESETS.map((tag) => {
          const on = activeTags.includes(tag);
          return (
            <button
              key={tag}
              type="button"
              className={on ? `${styles.tagBtn} ${styles.tagBtnActive}` : styles.tagBtn}
              onClick={() => toggleTag(tag)}
            >
              {tag}
            </button>
          );
        })}
      </div>
      <label className={styles.field}>
        <span>Ghi chú da đầu / dị ứng</span>
        <input
          type="text"
          maxLength={300}
          placeholder="VD: Nhạy cảm thuốc tẩy, dễ kích ứng vùng gáy..."
          value={allergyNote}
          onChange={(e) => onAllergyNote(e.target.value)}
        />
      </label>

      {needsChemicalAck && (
        <label className={styles.dangerBox}>
          <input
            type="checkbox"
            checked={chemicalAlertAck}
            onChange={(e) => onChemicalAlertAck(e.target.checked)}
          />
          <span>
            <strong>Xác nhận An toàn Hóa chất:</strong> Dịch vụ bạn chọn có hóa chất và hồ sơ có ghi nhận dị ứng. Thợ sẽ test da trước khi làm — tôi đã nắm rõ thông tin.
          </span>
        </label>
      )}
    </div>
  );
}
