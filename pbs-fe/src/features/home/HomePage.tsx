import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { getBranchBarbers, getPublicBootstrap } from '../../api/catalog.api';
import styles from './HomePage.module.css';

const TIER_ORDER: Record<string, number> = { MASTER: 0, SENIOR: 1, JUNIOR: 2 };
const TIER_FALLBACK_BIO: Record<string, string> = {
  MASTER: 'Nghệ nhân bậc thầy với kinh nghiệm dày dặn về tạo kiểu cổ điển, fade sắc nét và tư vấn dáng mặt chuyên sâu.',
  SENIOR: 'Thợ cắt tay nghề vững, thành thạo các kỹ thuật cắt tạo form, uốn nhuộm và chăm sóc tóc nam hiện đại.',
  JUNIOR: 'Thợ trẻ tỉ mỉ, năng động, được đào tạo bài bản theo chuẩn quy trình 20 phút của Phantom Barber.',
};

function formatVnd(n: number) {
  return `${n.toLocaleString('vi-VN')}₫`;
}

export function HomePage() {
  const { data } = useQuery({
    queryKey: ['public', 'bootstrap'],
    queryFn: () => getPublicBootstrap(),
    staleTime: 60_000,
  });

  const branches = data?.branches ?? [];
  const featuredServices = (data?.services ?? []).slice(0, 4);

  const barbersQ = useQuery({
    queryKey: ['public', 'home-barbers', branches.map((b) => b.branchId).join(',')],
    enabled: branches.length > 0,
    staleTime: 60_000,
    queryFn: async () => {
      const results = await Promise.all(
        branches.slice(0, 3).map(async (br) => {
          const list = await getBranchBarbers(br.branchId);
          return list.map((barber) => ({ ...barber, branchId: br.branchId, branchName: br.name }));
        }),
      );
      const seen = new Set<number>();
      return results
        .flat()
        .filter((b) => {
          if (seen.has(b.barberId)) return false;
          seen.add(b.barberId);
          return true;
        })
        .sort((a, b) => (TIER_ORDER[a.tierLevel] ?? 9) - (TIER_ORDER[b.tierLevel] ?? 9))
        .slice(0, 4);
    },
  });

  const featuredBarbers = barbersQ.data ?? [];

  return (
    <>
      <section className={styles.hero}>
        <img
          src="https://img1.wsimg.com/isteam/ip/05b9d739-addb-4350-9ab8-df49d1c41360/blob-23f92d0.png/:/cr=t:0%25,l:0%25,w:100%25,h:100%25/rs=w:600,cg:true"
          alt="Không gian Phantom Barber"
          className={styles.heroBg}
        />
        <div className={styles.heroScrim} />
        <div className={styles.heroBody}>
          <p className={styles.eyebrow}>EST. SAIGON · VICTORIAN BARBERSHOP &amp; LOUNGE</p>
          <h1 className={styles.heroTitle}>Phantom Barber</h1>
          <p className={styles.heroLead}>
            Không gian cắt tóc cổ điển chuẩn Anh quốc, đặt lịch lưới 20 phút chính xác, gợi ý kiểu tóc bằng AI offline và thưởng thức đồ uống tại Phantom Lounge.
          </p>
          <div className={styles.actions}>
            <Link to="/services" className="btn btnCta">Xem bảng dịch vụ</Link>
            <Link to="/styles" className="btn">Quét mặt AI chọn kiểu</Link>
            <Link to="/shop" className="btn">Shop &amp; Lounge</Link>
          </div>
        </div>
      </section>

      <section className={styles.band}>
        <div className={styles.splitEditorial}>
          <div>
            <p className={styles.eyebrow}>CLASSIC FOUNDATION</p>
            <h2 className={styles.bandTitle}>Được xây dựng trên nền tảng cổ điển</h2>
            <p>
              Tôn vinh nghệ thuật chải chuốt của những thập niên vàng son — từ đường cắt undercut sắc sảo, cạo khăn nóng thư giãn đến phong thái lịch lãm không bao giờ lỗi thời.
            </p>
          </div>
          <img
            src="/images/westminster-bigben.jpg"
            alt="Toàn cảnh cầu Westminster và tháp Big Ben buổi tối"
            className={styles.editorialSquareImg}
          />
        </div>
      </section>

      <section className={styles.band}>
        <div className={styles.splitEditorial}>
          <img src="/images/craft-interior.jpg" alt="Thợ cắt tóc Phantom Barber" className={styles.editorialImg} />
          <div>
            <p className={styles.eyebrow}>THE CRAFT</p>
            <h2 className={styles.bandTitle}>Chuẩn mực từng nhát kéo</h2>
            <p>
              Mỗi khung giờ tại Phantom Barber được thiết kế theo bước 20 phút khoa học — đủ thời gian tư vấn dáng mặt, kiểm tra an toàn hóa chất và hoàn thiện đường fade sắc nét.
            </p>
            <Link to="/styles" className="btn">Thử quét mặt AI offline</Link>
          </div>
        </div>
      </section>

      <section className={styles.heritageBanner}>
        <img
          src="/images/british-gentlemen.jpg"
          alt="Lấy cảm hứng từ những quý ông Anh Quốc"
          className={styles.heritageBg}
        />
        <div className={styles.heritageScrim} />
        <div className={styles.heritageBody}>
          <p className={styles.heritageEyebrow}>DI SẢN CỦA CHÚNG TÔI</p>
          <h2 className={styles.heritageTitle}>Lấy cảm hứng từ những quý ông Anh Quốc</h2>
          <p className={styles.heritageText}>
            Phong thái quý ông Anh Quốc từ lâu đã được định nghĩa bởi sự điềm tĩnh, đường nét chỉn chu và lòng tôn trọng tuyệt đối dành cho nghệ thuật cắt tỉa thủ công.
          </p>
          <p className={styles.heritageText}>
            Tại Phantom Barber, tinh thần cổ điển ấy được tiếp nối trong không gian hiện đại — nơi từng nhát kéo chuẩn xác, mùi gỗ trầm ấm và ly đồ uống Lounge hòa quyện thành nghi thức chăm sóc bản thân trọn vẹn.
          </p>
          <Link to="/book" className={styles.heritageBtn}>
            ĐẶT LỊCH NGAY
          </Link>
        </div>
      </section>

      {featuredServices.length > 0 && (
        <section className={styles.band}>
          <div className={styles.bandHead}>
            <div>
              <p className={styles.eyebrow}>MENU DỊCH VỤ</p>
              <h2 className={styles.bandTitle}>Chăm sóc Quý ông</h2>
            </div>
            <Link to="/services" className={styles.cardLink}>Xem toàn bộ bảng giá</Link>
          </div>
          <div className={styles.servicesGrid}>
            {featuredServices.map((s) => (
              <article key={s.serviceId} className={styles.card}>
                <div className={styles.svcImgWrap}>
                  <img
                    src={s.imageUrl ?? '/images/svc-signature-cut.jpg'}
                    alt={s.name}
                    className={styles.svcImg}
                  />
                </div>
                <h3>{s.name}</h3>
                <p>{s.description ?? 'Dịch vụ chăm sóc chuẩn Phantom Barber.'}</p>
                {s.hasChemical && <span className="badge badgeWarn">Có sử dụng hóa chất</span>}
                <div className={styles.cardFoot}>
                  <span className="tabular">{s.durationMinutes} phút · <strong>{formatVnd(s.price)}</strong></span>
                  <Link to={`/book?serviceId=${s.serviceId}`} className={styles.cardLink}>Đặt lịch</Link>
                </div>
              </article>
            ))}
          </div>
        </section>
      )}

      <section className={styles.band}>
        <div className={styles.bandHead}>
          <div>
            <p className={styles.eyebrow}>MASTER BARBERS</p>
            <h2 className={styles.bandTitle}>Đội ngũ Thợ cắt</h2>
          </div>
          <Link to="/branches" className={styles.cardLink}>Xem toàn bộ theo chi nhánh</Link>
        </div>

        {featuredBarbers.length > 0 ? (
          <div className={styles.barbersGrid}>
            {featuredBarbers.map((barber) => (
              <article key={barber.barberId} className={styles.barberCard}>
                <div className={styles.barberCardHead}>
                  <span className={barber.tierLevel === 'MASTER' ? styles.tierMaster : styles.tierBadge}>
                    {barber.tierLevel}
                  </span>
                  <span className={styles.barberBranch}>{barber.branchName}</span>
                </div>
                <h3 className={styles.barberCardName}>{barber.fullName}</h3>
                <p className={styles.barberBio}>
                  {barber.bio?.trim() || TIER_FALLBACK_BIO[barber.tierLevel] || TIER_FALLBACK_BIO.SENIOR}
                </p>
                <div className={styles.cardFoot}>
                  <span className={styles.barberSvcCount}>{barber.serviceIds.length} dịch vụ chuyên môn</span>
                  <Link to={`/book?branchId=${barber.branchId}`} className={styles.cardLink}>Đặt lịch</Link>
                </div>
              </article>
            ))}
          </div>
        ) : (
          <div className={styles.showcaseGrid}>
            <img src="/images/barber-master.jpg" alt="Master Barber Phantom" className={styles.portraitImg} />
            <div className={styles.showcaseBody}>
              <p>
                Phân bậc rõ ràng từ Junior, Senior đến Master Barber. Khách hàng thành viên được toàn quyền chọn thợ cắt đích danh, lưu ghi chú chất tóc và hồ sơ dị ứng trên toàn chuỗi.
              </p>
              <div className={styles.actions}>
                <Link to="/branches" className="btn btnCta">Xem đội ngũ theo chi nhánh</Link>
                <Link to="/book" className="btn">Đặt lịch ngay</Link>
              </div>
            </div>
          </div>
        )}
      </section>

      <section className={styles.band}>
        <div className={styles.showcaseGrid}>
          <img src="/images/lounge-shelf.jpg" alt="Kệ sản phẩm và Phantom Lounge" className={styles.shelfImg} />
          <div className={styles.showcaseBody}>
            <p className={styles.eyebrow}>PHANTOM LOUNGE &amp; APOTHECARY</p>
            <h2 className={styles.bandTitle}>Sáp vuốt &amp; Cocktail 18+</h2>
            <p>
              Khám phá sáp vuốt tóc Matte Clay, Cold Brew Tonic và Smoked Old Fashioned (18+). Kiểm tra tồn kho thực tế tại từng chi nhánh và đặt trước đồ uống ngay khi đặt lịch cắt.
            </p>
            <div className={styles.actions}>
              <Link to="/shop" className="btn btnCta">Khám phá Shop &amp; Lounge</Link>
            </div>
          </div>
        </div>
      </section>

      {branches.length > 0 && (
        <section className={styles.band}>
          <div className={styles.bandHead}>
            <div>
              <p className={styles.eyebrow}>HỆ THỐNG CƠ SỞ</p>
              <h2 className={styles.bandTitle}>Chi nhánh Phantom</h2>
            </div>
            <Link to="/branches" className={styles.cardLink}>Xem lịch nghỉ &amp; thợ</Link>
          </div>
          <div className={styles.branchGrid}>
            {branches.map((b) => (
              <article key={b.branchId} className={styles.card}>
                <h3>{b.name}</h3>
                <p>{b.address}</p>
                <p className="tabular">{b.openTime} – {b.closeTime} · {b.phone}</p>
              </article>
            ))}
          </div>
        </section>
      )}
    </>
  );
}
