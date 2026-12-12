import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { getPublicPostBySlug, getPublicPosts } from '../../api/catalog.api';
import { getErrorMessage } from '../../api/client';
import { Pagination } from '../../components/Pagination';
import styles from './BlogPublicPages.module.css';

const BLOG_PAGE_SIZE = 6;

export function BlogListPage() {
  const [page, setPage] = useState(1);

  const { data, isLoading, error } = useQuery({
    queryKey: ['public', 'posts', page],
    queryFn: () => getPublicPosts(page, BLOG_PAGE_SIZE),
    staleTime: 60_000,
  });

  if (isLoading) return <p>Đang tải bài viết...</p>;
  if (error) return <div className="alert alertBad">{getErrorMessage(error)}</div>;

  const items = data?.items ?? [];
  const total = data?.meta?.total ?? items.length;

  return (
    <section className={styles.blogShell}>
      <header className={styles.blogHeader}>
        <p className={styles.kicker}>PHANTOM JOURNAL</p>
        <h1>Tạp chí Phantom</h1>
        <p className={styles.blogSub}>Góc chia sẻ về phong cách quý ông, kỹ thuật chăm sóc tóc và văn hóa Lounge.</p>
      </header>
      {items.length === 0 ? (
        <p className={styles.emptyText}>Chưa có bài viết nào được xuất bản.</p>
      ) : (
        <>
          <div className={styles.grid}>
            {items.map((p) => (
              <article key={p.postId} className={styles.card}>
                <Link to={`/blog/${p.slug}`} className={styles.thumbWrap}>
                  {p.thumbnailUrl ? (
                    <img src={p.thumbnailUrl} alt={p.title} className={styles.thumb} />
                  ) : (
                    <div className={styles.thumbPlaceholder}>JOURNAL</div>
                  )}
                </Link>
                <h2 className={styles.cardHeader}>{p.title}</h2>
                <p className={styles.cardDesc}>{p.summary}</p>
                <div className={styles.cardFooter}>
                  <Link to={`/blog/${p.slug}`} className="btn btnSm">Đọc tiếp</Link>
                </div>
              </article>
            ))}
          </div>
          <Pagination
            page={page}
            pageSize={BLOG_PAGE_SIZE}
            totalItems={total}
            itemLabel="bài viết"
            onPageChange={(next) => {
              setPage(next);
              window.scrollTo({ top: 0, behavior: 'smooth' });
            }}
          />
        </>
      )}
    </section>
  );
}

export function BlogDetailPage() {
  const { slug } = useParams();
  const { data, isLoading, error } = useQuery({
    queryKey: ['public', 'post', slug],
    queryFn: () => getPublicPostBySlug(slug ?? ''),
    enabled: Boolean(slug),
  });

  if (isLoading) return <p>Đang tải bài viết...</p>;
  if (error || !data) return <div className="alert alertBad">{getErrorMessage(error)}</div>;

  return (
    <article className={styles.article}>
      <p><Link to="/blog">← Quay lại Blog</Link></p>
      {data.thumbnailUrl && (
        <img src={data.thumbnailUrl} alt={data.title} className={styles.coverImg} />
      )}
      <h1>{data.title}</h1>
      {data.summary && <p className={styles.summary}>{data.summary}</p>}
      <div className={styles.body}>{data.content}</div>
    </article>
  );
}
