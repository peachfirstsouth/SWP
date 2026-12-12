import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getAdminPolicies, updateAdminPolicies } from '../../api/admin.api';
import { getErrorMessage } from '../../api/client';
import styles from './AdminPoliciesPage.module.css';

export function AdminPoliciesPage() {
  const qc = useQueryClient();
  const { data, isLoading, error } = useQuery({
    queryKey: ['admin', 'policies'],
    queryFn: getAdminPolicies,
  });

  const [draft, setDraft] = useState<Record<string, string>>({});

  useEffect(() => {
    if (data) {
      const next: Record<string, string> = {};
      for (const p of data) next[p.policyKey] = p.policyValue;
      setDraft(next);
    }
  }, [data]);

  const mut = useMutation({
    mutationFn: updateAdminPolicies,
    onSuccess: (updated) => {
      qc.setQueryData(['admin', 'policies'], updated);
    },
  });

  if (isLoading) return <p>Đang tải 27 khóa chính sách...</p>;
  if (error) return <div className="alert alertBad">{getErrorMessage(error)}</div>;

  const items = data ?? [];

  function saveAll() {
    const payload = items.map((p) => ({
      policyKey: p.policyKey,
      policyValue: draft[p.policyKey] ?? p.policyValue,
    }));
    mut.mutate(payload);
  }

  return (
    <section>
      <div className={styles.headRow}>
        <div>
          <h1>Chính sách Hệ thống ({items.length} khóa)</h1>
          <p className={styles.sub}>Mọi thay đổi tự động xóa cache PolicyService và Public Bootstrap ngay lập tức.</p>
        </div>
        <button type="button" className="btn btnCta" disabled={mut.isPending} onClick={saveAll}>
          {mut.isPending ? 'Đang lưu...' : 'Lưu toàn bộ'}
        </button>
      </div>

      {mut.isError && <div className="alert alertBad">{getErrorMessage(mut.error)}</div>}
      {mut.isSuccess && <div className="alert alertOk">Đã cập nhật chính sách thành công.</div>}

      <div className={styles.list}>
        {items.filter((p) => !p.policyKey.startsWith('MAX_DISCOUNT_')).map((p) => (
          <div key={p.policyKey} className={styles.row}>
            <div className={styles.info}>
              <code className={styles.key}>{p.policyKey}</code>
              <p className={styles.desc}>{p.description}</p>
            </div>
            <input
              aria-label={p.policyKey}
              className={styles.valInput}
              value={draft[p.policyKey] ?? ''}
              onChange={(e) => setDraft((prev) => ({ ...prev, [p.policyKey]: e.target.value }))}
            />
          </div>
        ))}
      </div>
    </section>
  );
}
