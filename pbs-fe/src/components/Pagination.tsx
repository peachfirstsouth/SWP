import { ChevronLeft, ChevronRight } from 'lucide-react';

interface PaginationProps {
  page: number;
  pageSize: number;
  totalItems: number;
  onPageChange: (nextPage: number) => void;
  itemLabel?: string;
}

type PageToken = number | 'ellipsis-left' | 'ellipsis-right';

function buildPageTokens(current: number, total: number): PageToken[] {
  if (total <= 7) {
    return Array.from({ length: total }, (_, i) => i + 1);
  }
  if (current <= 4) {
    return [1, 2, 3, 4, 5, 'ellipsis-right', total];
  }
  if (current >= total - 3) {
    return [1, 'ellipsis-left', total - 4, total - 3, total - 2, total - 1, total];
  }
  return [1, 'ellipsis-left', current - 1, current, current + 1, 'ellipsis-right', total];
}

export function Pagination({
  page,
  pageSize,
  totalItems,
  onPageChange,
  itemLabel = 'sản phẩm',
}: PaginationProps) {
  const totalPages = Math.max(1, Math.ceil(totalItems / pageSize));
  if (totalItems === 0 || totalPages <= 1) return null;

  const safePage = Math.min(Math.max(1, page), totalPages);
  const tokens = buildPageTokens(safePage, totalPages);

  return (
    <nav className="paginationBar" aria-label="Phân trang">
      <span className="paginationInfo">
        Trang <strong>{safePage}</strong> / {totalPages} · {totalItems} {itemLabel}
      </span>
      <div className="paginationBtns">
        <button
          type="button"
          className="pageBtn"
          disabled={safePage <= 1}
          onClick={() => onPageChange(safePage - 1)}
          aria-label="Trang trước"
        >
          <ChevronLeft size={15} />
          <span>Trước</span>
        </button>

        {tokens.map((tok) =>
          typeof tok === 'number' ? (
            <button
              key={tok}
              type="button"
              className={tok === safePage ? 'pageBtn pageBtnActive' : 'pageBtn'}
              aria-current={tok === safePage ? 'page' : undefined}
              onClick={() => onPageChange(tok)}
            >
              {tok}
            </button>
          ) : (
            <span key={tok} className="pageEllipsis" aria-hidden="true">…</span>
          ),
        )}

        <button
          type="button"
          className="pageBtn"
          disabled={safePage >= totalPages}
          onClick={() => onPageChange(safePage + 1)}
          aria-label="Trang sau"
        >
          <span>Sau</span>
          <ChevronRight size={15} />
        </button>
      </div>
    </nav>
  );
}
