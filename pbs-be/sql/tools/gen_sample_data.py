#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Sinh file 03_seed_sample_data.sql (dữ liệu mẫu quy mô lớn, nhất quán nghiệp vụ) cho Phantom Barber.

Quy mô mặc định:
  - 2 chi nhánh (Quận 1, Thảo Điền)
  - 1 Admin tổng, 2 Branch Manager, 4 Staff, 10 Barber (5/chi nhánh)
  - 3.000 khách hàng (2.000 có tài khoản CUSTOMER + 1.000 vãng lai/Guest)
  - ~100.000 giao dịch thanh toán (Payments: ~70.000 BOOKING + ~30.000 POS/Lounge)
  - Logic lịch hẹn chặt chẽ:
      * Ngày < TODAY: chỉ trạng thái kết thúc (COMPLETED / CANCELLED / NO_SHOW), 0 lịch treo ghế.
      * Ngày == TODAY (NOW = 14:30): ca sáng COMPLETED/CANCELLED/NO_SHOW; đang cắt IN_PROGRESS;
        sắp cắt CHECKED_IN/CONFIRMED; chiều tối CONFIRMED/PENDING_CONFIRMATION.
      * Ngày > TODAY: chỉ CONFIRMED / PENDING_CONFIRMATION / CANCELLED (0 CHECKED_IN/IN_PROGRESS/COMPLETED/NO_SHOW).
      * Không trùng giờ trên cùng 1 thợ, không vượt khung ca sáng (09:00-13:00) / chiều tối (14:00-21:00).
      * BranchInventories khớp 100% tổng sổ cái InventoryTransactions (>= 0).
      * Customers.CompletedBookingCount khớp 100% số lịch COMPLETED thực tế.

Cách chạy:
  python gen_sample_data.py                        # mặc định TODAY=2026-12-17, ~100.000 Payments
  python gen_sample_data.py --today 2026-12-17 --target-payments 100000
"""
import argparse
import datetime as dt
import os
import random
from collections import defaultdict

HASH = '$2a$11$QspKmpwzVABNlek50O.6O.Lyfm6kawCxDqy9ntDpxiPqqCTXFz4PW'  # BCrypt cost 11 của "Admin@123"

ap = argparse.ArgumentParser()
ap.add_argument('--today', default='2026-12-17')
ap.add_argument('--now', default='14:30', help='giờ hiện tại trong ngày today (HH:MM)')
ap.add_argument('--target-payments', type=int, default=100000)
ap.add_argument('--customers', type=int, default=3000)
ap.add_argument('--seed', type=int, default=20261217)
ap.add_argument('--out', default=os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '03_seed_sample_data.sql'))
args = ap.parse_args()

rnd = random.Random(args.seed)
TODAY = dt.date.fromisoformat(args.today)
hh, mm = (int(x) for x in args.now.split(':'))
NOW = dt.datetime.combine(TODAY, dt.time(hh, mm))
MONDAY = TODAY - dt.timedelta(days=TODAY.weekday())

HO = ['Nguyễn', 'Trần', 'Lê', 'Phạm', 'Hoàng', 'Huỳnh', 'Phan', 'Vũ', 'Võ', 'Đặng', 'Bùi', 'Đỗ', 'Hồ', 'Ngô', 'Dương', 'Lý']
DEM = ['Văn', 'Minh', 'Quốc', 'Anh', 'Đức', 'Gia', 'Tuấn', 'Hoàng', 'Thanh', 'Hữu', 'Đình', 'Trung', 'Bảo', 'Khánh', 'Nhật']
TEN = ['Nam', 'Hùng', 'Dũng', 'Tuấn', 'Khang', 'Phúc', 'Long', 'Khoa', 'Huy', 'Đạt', 'Phong', 'Tài', 'Việt', 'Cường', 'Sơn',
       'Bình', 'Kiên', 'Lâm', 'Quân', 'Thịnh', 'Vinh', 'Hiếu', 'Nghĩa', 'Trung', 'Toàn', 'Nhân', 'Khôi', 'Hải', 'Tùng', 'An']

BARBER_NOTES = [
    'Tóc dày, cắt fade thấp 0.5, tỉa mỏng phần đỉnh',
    'Khách thích side part 7/3, không cạo sát mai',
    'Da đầu hơi nhạy cảm, dùng dầu gội dịu nhẹ',
    'Tóc xoăn tự nhiên, giữ độ dài mái 4cm',
    'Undercut gọn 2 bên, vuốt sáp mờ',
    'Tóc mỏng, sấy phồng nhẹ, không dùng gôm cứng',
    'Buzz cut 6mm đều, cạo viền sắc nét',
    'Khách quen thích cắt nhanh 40p, ít nói chuyện',
]
DISCOUNT_REASONS = [
    'Voucher giấy khách hàng thân thiết',
    'Ưu đãi sinh nhật thành viên',
    'Phiếu giảm giá khai trương tháng',
    'Voucher đối tác doanh nghiệp',
]
ALLERGY_POOL = [
    ('Thuốc tẩy, Amoniac', 'Da đầu nhạy cảm với thuốc tẩy mạnh'),
    ('Paraben, Hương liệu', 'Tránh dầu gội nhiều hương liệu'),
    ('Thuốc uốn lạnh', 'Từng kích ứng khi uốn lạnh'),
    ('Thuốc nhuộm PPD', 'Chỉ dùng thuốc nhuộm hữu cơ'),
]


def rand_name():
    return f'{rnd.choice(HO)} {rnd.choice(DEM)} {rnd.choice(TEN)}'


def q(v):
    if v is None:
        return 'NULL'
    if isinstance(v, bool):
        return '1' if v else '0'
    if isinstance(v, int):
        return str(v)
    if isinstance(v, dt.datetime):
        return f"'{v.strftime('%Y-%m-%dT%H:%M:%S')}'"
    if isinstance(v, dt.date):
        return f"'{v.isoformat()}'"
    if isinstance(v, dt.time):
        return f"'{v.strftime('%H:%M:%S')}'"
    s = str(v).replace("'", "''")
    return f"N'{s}'"


def write_table(f, table, cols, rows, identity=False, chunk=500, go_every=2000):
    if not rows:
        return
    f.write(f'-- {table}: {len(rows)} dòng x {len(cols)} cột\n')
    col_list = ', '.join(cols)
    if identity:
        f.write(f'SET IDENTITY_INSERT dbo.{table} ON;\n')
    in_batch = 0
    for i in range(0, len(rows), chunk):
        part = rows[i:i + chunk]
        f.write(f'INSERT INTO dbo.{table} ({col_list}) VALUES\n')
        f.write(',\n'.join('(' + ','.join(q(v) for v in r) + ')' for r in part))
        f.write(';\n')
        in_batch += len(part)
        if in_batch >= go_every and (i + chunk) < len(rows):
            if identity:
                f.write(f'SET IDENTITY_INSERT dbo.{table} OFF;\n')
            f.write('GO\n')
            if identity:
                f.write(f'SET IDENTITY_INSERT dbo.{table} ON;\n')
            in_batch = 0
    if identity:
        f.write(f'SET IDENTITY_INSERT dbo.{table} OFF;\n')
    f.write('GO\n\n')


def main():
    # =========================================================================
    # 1. CHI NHÁNH (2)
    # =========================================================================
    created_base = dt.datetime(2023, 12, 1, 9, 0, 0)
    branches = [
        (1, 'CN-Q1', 'Phantom Barber Quận 1', '128 Lý Tự Trọng, P. Bến Thành, Q.1, TP.HCM', '02838220001',
         dt.time(9, 0), dt.time(21, 0), None, None, None, None, None, True, created_base, created_base),
        (2, 'CN-TD', 'Phantom Barber Thảo Điền', '42 Xuân Thủy, P. Thảo Điền, TP. Thủ Đức, TP.HCM', '02838220002',
         dt.time(9, 0), dt.time(21, 0), None, None, None, None, None, True, created_base, created_base),
    ]

    # =========================================================================
    # 2. NHÂN SỰ (1 Admin + 2 BM + 4 Staff + 10 Barber = 17) & 3.000 KHÁCH
    # =========================================================================
    users = []
    # 1 Admin
    users.append((1, 'ADMIN', None, 'Nguyễn Hoàng Minh', '0900000001', 'admin@phantombarber.vn', HASH, None, 0, None, True, created_base, created_base))
    # 2 Branch Managers
    users.append((2, 'BRANCH_MANAGER', 1, 'Trần Quốc Bảo', '0900000011', 'bm.q1@phantombarber.vn', HASH, None, 0, None, True, created_base, created_base))
    users.append((3, 'BRANCH_MANAGER', 2, 'Lê Anh Tuấn', '0900000012', 'bm.td@phantombarber.vn', HASH, None, 0, None, True, created_base, created_base))
    # 4 Staff (2/branch)
    staff_specs = [
        (4, 1, 'Phạm Thanh Thảo', '0900000021', 'staff1.q1@phantombarber.vn'),
        (5, 1, 'Võ Minh Ngọc', '0900000022', 'staff2.q1@phantombarber.vn'),
        (6, 2, 'Đặng Thu Hà', '0900000023', 'staff1.td@phantombarber.vn'),
        (7, 2, 'Bùi Khánh Linh', '0900000024', 'staff2.td@phantombarber.vn'),
    ]
    for uid, bid, name, phone, email in staff_specs:
        users.append((uid, 'STAFF', bid, name, phone, email, HASH, None, 0, None, True, created_base, created_base))

    # 10 Barbers (5/branch: 1 MASTER, 2 SENIOR, 2 JUNIOR)
    barber_specs = [
        (8,  1, 'MASTER', 'Nguyễn Đức Hùng',  '0900000101', 'Master Barber 9 năm kinh nghiệm, chuyên Classic & Fade.'),
        (9,  1, 'SENIOR', 'Trần Gia Huy',     '0900000102', 'Senior Barber chuyên Textured, Undercut & Uốn tạo kiểu.'),
        (10, 1, 'SENIOR', 'Lê Minh Khang',    '0900000103', 'Senior Barber chuyên Nhuộm thời trang & Skin Fade.'),
        (11, 1, 'JUNIOR', 'Phạm Tuấn Đạt',    '0900000104', 'Barber trẻ tỉ mỉ, chuyên cắt gọn công sở & gội dưỡng sinh.'),
        (12, 1, 'JUNIOR', 'Hoàng Trung Kiên', '0900000105', 'Barber trẻ năng động, chuyên Crop & Side Part.'),
        (13, 2, 'MASTER', 'Vũ Quốc Việt',     '0900000106', 'Master Barber 10 năm kinh nghiệm, chuyên Grooming & Tẩy nhuộm.'),
        (14, 2, 'SENIOR', 'Đỗ Hải Phong',     '0900000107', 'Senior Barber chuyên Pompadour & Uốn Premlock.'),
        (15, 2, 'SENIOR', 'Hồ Nhật Quang',    '0900000108', 'Senior Barber chuyên Fade Châu Âu & chăm sóc râu.'),
        (16, 2, 'JUNIOR', 'Ngô Bảo Long',     '0900000109', 'Barber trẻ chuyên Layer nam & gội thư giãn.'),
        (17, 2, 'JUNIOR', 'Dương Minh Quân',  '0900000110', 'Barber trẻ chuyên Buzz Cut & Fade sạch.'),
    ]
    barbers = []
    barbers_by_branch = {1: [], 2: []}
    staff_by_branch = {1: [4, 5], 2: [6, 7]}
    bm_by_branch = {1: 2, 2: 3}

    for uid, bid, tier, name, phone, bio in barber_specs:
        email = f'barber{uid}@phantombarber.vn'
        users.append((uid, 'BARBER', bid, name, phone, email, HASH, None, 0, None, True, created_base, created_base))
        barbers.append((uid, tier, bio, True, created_base, created_base))
        barbers_by_branch[bid].append((uid, tier))

    # 3.000 Customers: 2.000 có tài khoản (UserId 18..2017) + 1.000 Guest/Walk-in (UserId NULL)
    total_customers = args.customers
    acct_customers = int(total_customers * 2 // 3)
    customers = []
    cust_is_account = {}
    cust_has_allergy = {}
    cust_home_branch = {}

    for cid in range(1, total_customers + 1):
        name = rand_name()
        c_created = dt.datetime(2023, 12, 15, 9, 0) + dt.timedelta(days=rnd.randint(0, 700))
        if c_created > NOW:
            c_created = NOW - dt.timedelta(days=1)
        allergy_tags, allergy_note = (None, None)
        if rnd.random() < 0.08:
            allergy_tags, allergy_note = rnd.choice(ALLERGY_POOL)
            cust_has_allergy[cid] = True
        else:
            cust_has_allergy[cid] = False
        cust_home_branch[cid] = 1 if (cid % 2 == 1) else 2

        if cid <= acct_customers:
            uid = 17 + cid
            phone = f'0900{100000 + cid:06d}'
            email = f'khach{cid}@example.vn' if cid <= 500 else None
            users.append((uid, 'CUSTOMER', None, name, phone, email, HASH, None, 0, None, True, c_created, c_created))
            customers.append([cid, uid, None, None, allergy_tags, allergy_note, 0, None, c_created, c_created])
            cust_is_account[cid] = True
        else:
            g_idx = cid - acct_customers
            g_phone = f'0910{g_idx:06d}'
            customers.append([cid, None, name, g_phone, allergy_tags, allergy_note, 0, None, c_created, c_created])
            cust_is_account[cid] = False

    # =========================================================================
    # 3. DỊCH VỤ (10), KỸ NĂNG THỢ & SẢN PHẨM (18)
    # =========================================================================
    # Categories từ 02_seed_reference_v4_3.sql: 1-3 SERVICE, 4-6 PRODUCT
    services = [
        (1,  1, 'Cắt tóc Classic',                'Cắt thiết kế theo dáng mặt, gội xả sạch',            None, 40,  150000, False, True, created_base, created_base),
        (2,  1, 'Cắt + Gội + Tạo kiểu Signature', 'Combo trọn gói cắt, gội massage, sấy tạo kiểu',      None, 60,  250000, False, True, created_base, created_base),
        (3,  1, 'Cạo râu Khăn nóng',              'Ủ khăn nóng tinh dầu, cạo sát và dưỡng ẩm sau cạo',  None, 20,   80000, False, True, created_base, created_base),
        (4,  1, 'Fade & Line-up Chuyên sâu',      'Skin fade sắc nét kèm chỉnh viền trán và gáy',        None, 40,  180000, False, True, created_base, created_base),
        (5,  2, 'Uốn Premlock / Textured',        'Uốn tạo phồng tự nhiên, giữ nếp 2-3 tháng',           None, 80,  450000, True,  True, created_base, created_base),
        (6,  2, 'Nhuộm Thời trang',               'Nhuộm màu thời trang kèm dưỡng phục hồi',             None, 60,  380000, True,  True, created_base, created_base),
        (7,  2, 'Tẩy & Nhuộm Platinum',           'Nâng tông và nhuộm màu sáng (chỉ Senior/Master)',     None, 100, 650000, True,  True, created_base, created_base),
        (8,  3, 'Gội đầu Dưỡng sinh',             'Gội thảo dược, bấm huyệt cổ vai gáy thư giãn',       None, 40,  140000, False, True, created_base, created_base),
        (9,  3, 'Chăm sóc da mặt Nam giới',       'Làm sạch sâu, hút bã nhờn, đắp mặt nạ cấp ẩm',        None, 40,  220000, False, True, created_base, created_base),
        (10, 3, 'Tẩy tế bào chết & Đắp mặt nạ',   'Tẩy tế bào chết nhẹ dịu và đắp mặt nạ đất sét',      None, 20,   90000, False, True, created_base, created_base),
    ]
    svc_map = {s[0]: s for s in services}

    barber_services = []
    barber_allowed_svcs = {}
    for uid, bid, tier, _, _, _ in barber_specs:
        allowed = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10] if tier in ('MASTER', 'SENIOR') else [1, 2, 3, 4, 5, 6, 8, 9, 10]
        barber_allowed_svcs[uid] = allowed
        for sid in allowed:
            barber_services.append((uid, sid))

    products = [
        # Cat 4: Grooming & Sáp vuốt (retail)
        (1,  4, 'PB-WAX-001', 'Sáp vuốt tóc Phantom Matte Clay 100g',  'Giữ nếp cao, hoàn thiện mờ tự nhiên',      None, 320000, 140000, False, False, True, created_base, created_base),
        (2,  4, 'PB-POM-002', 'Pomade gốc nước Classic Shine 100g',    'Độ bóng vừa, dễ gội rửa',                  None, 350000, 155000, False, False, True, created_base, created_base),
        (3,  4, 'PB-SPR-003', 'Gôm xịt giữ nếp Extra Hold 300ml',      'Khóa nếp suốt 12 giờ, không bết',          None, 240000, 100000, False, False, True, created_base, created_base),
        (4,  4, 'PB-BRD-004', 'Dầu dưỡng râu Cedarwood 30ml',          'Mềm râu, hương gỗ tuyết tùng nam tính',    None, 290000, 120000, False, False, True, created_base, created_base),
        (5,  4, 'PB-PWD-005', 'Bột tạo phồng Volume Powder 20g',       'Tăng độ phồng tức thì cho tóc mỏng',       None, 210000,  85000, False, False, True, created_base, created_base),
        (6,  4, 'PB-CMB-006', 'Lược tạo kiểu Carbon Chống tĩnh điện',  'Chịu nhiệt cao khi sấy tạo kiểu',          None, 150000,  55000, False, False, True, created_base, created_base),
        # Cat 5: Chăm sóc cá nhân (retail)
        (7,  5, 'PB-SHP-007', 'Dầu gội Bạc hà Thanh mát 500ml',        'Làm sạch sâu da đầu, mát lạnh sảng khoái', None, 280000, 115000, False, False, True, created_base, created_base),
        (8,  5, 'PB-CLN-008', 'Sữa rửa mặt Than tre Kiềm dầu 150ml',   'Giảm bóng dầu, ngăn ngừa mụn cho nam',     None, 220000,  90000, False, False, True, created_base, created_base),
        (9,  5, 'PB-SER-009', 'Tinh dầu dưỡng tóc Argan 50ml',         'Phục hồi tóc khô xơ sau uốn nhuộm',        None, 310000, 130000, False, False, True, created_base, created_base),
        (10, 5, 'PB-PRF-010', 'Nước hoa Mini Noir Wood 15ml',          'Hương gỗ trầm và tiêu đen lịch lãm',       None, 420000, 180000, False, False, True, created_base, created_base),
        # Cat 6: Phantom Lounge (preorderable)
        (11, 6, 'PB-LNG-011', 'Old Fashioned Bourbon (18+)',           'Cocktail cổ điển vị bourbon và cam cháy',  None, 160000,  55000, True,  True,  True, created_base, created_base),
        (12, 6, 'PB-LNG-012', 'Negroni Classic (18+)',                 'Gin, Campari và Sweet Vermouth',           None, 155000,  52000, True,  True,  True, created_base, created_base),
        (13, 6, 'PB-LNG-013', 'Whiskey Sour (18+)',                    'Whiskey cân bằng vị chanh tươi dịu nhẹ',   None, 150000,  50000, True,  True,  True, created_base, created_base),
        (14, 6, 'PB-LNG-014', 'Cold Brew Cam Sả',                      'Cà phê ủ lạnh 18 giờ cùng cam vàng',       None,  75000,  22000, False, True,  True, created_base, created_base),
        (15, 6, 'PB-LNG-015', 'Espresso Tonic',                        'Espresso đậm vị kết hợp tonic mát lạnh',   None,  70000,  20000, False, True,  True, created_base, created_base),
        (16, 6, 'PB-LNG-016', 'Trà Đào Cam Sả',                        'Thức uống thanh nhiệt không cồn',          None,  65000,  18000, False, True,  True, created_base, created_base),
        (17, 6, 'PB-LNG-017', 'Croissant Bơ Pháp',                     'Bánh sừng bò nướng giòn mỗi sáng',         None,  55000,  20000, False, True,  True, created_base, created_base),
        (18, 6, 'PB-LNG-018', 'Brownie Socola Đen',                    'Bánh socola đậm vị dùng kèm cà phê',       None,  60000,  22000, False, True,  True, created_base, created_base),
    ]
    prod_map = {p[0]: p for p in products}
    retail_pids = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10]
    lounge_pids = [11, 12, 13, 14, 15, 16, 17, 18]

    # =========================================================================
    # 4. SINH LỊCH HẸN, ĐƠN POS/LOUNGE & ~100.000 GIAO DỊCH (PAYMENTS)
    # =========================================================================
    # Mục tiêu: ~70% Payments từ BOOKING (COMPLETED), ~30% từ POS (Lounge pre-order + POS bán lẻ)
    target_payments = args.target_payments
    target_completed_bookings = int(target_payments * 0.70)
    target_pos_payments = target_payments - target_completed_bookings

    # Tính số ngày quá khứ sao cho mỗi ngày 10 thợ nhận ~65 lịch hoàn tất (hợp lý: 6.5 lịch/thợ/ngày)
    hist_days = max(30, int(target_completed_bookings / 65))
    start_date = TODAY - dt.timedelta(days=hist_days)

    bookings = []
    booking_services = []
    orders = []
    order_items = []
    payments = []
    inv_txs = []
    violations = []
    completed_count = defaultdict(int)
    sold_qty = defaultdict(int)

    booking_id = 0
    booking_svc_id = 0
    order_id = 0
    order_item_id = 0
    payment_id = 0
    inv_tx_id = 0
    violation_id = 0
    payos_code = 9000000001

    # Phân bổ khách theo phân phối Zipf nhẹ để có khách quen (>1 lần) và khách mới
    def pick_customer(bid):
        # 75% chọn khách cùng chi nhánh quen thuộc, 25% ngẫu nhiên toàn chuỗi
        if rnd.random() < 0.75:
            cid = rnd.randint(1, total_customers // 2) * 2 - (1 if bid == 1 else 0)
            if cid > total_customers:
                cid = total_customers
        else:
            cid = rnd.randint(1, total_customers)
        return cid

    def pick_services_for_barber(barber_uid, max_dur):
        allowed = barber_allowed_svcs[barber_uid]
        r = rnd.random()
        if r < 0.45:
            sids = [1]
        elif r < 0.65:
            sids = [2]
        elif r < 0.78:
            sids = [4]
        elif r < 0.85:
            sids = [1, 3]
        elif r < 0.90:
            sids = [8]
        elif r < 0.94:
            sids = [5] if 5 in allowed else [2]
        elif r < 0.97:
            sids = [6] if 6 in allowed else [2]
        elif r < 0.99:
            sids = [9]
        else:
            sids = [7] if 7 in allowed else [2]
        dur = sum(svc_map[s][5] for s in sids)
        if dur > max_dur:
            sids = [1] if max_dur >= 40 else [3]
            dur = sum(svc_map[s][5] for s in sids)
        return sids, dur

    def add_booking(bid, barber_uid, start_dt, sids, dur, status, source=None, with_lounge=False):
        nonlocal booking_id, booking_svc_id, order_id, order_item_id, payment_id, inv_tx_id, violation_id, payos_code
        booking_id += 1
        cid = pick_customer(bid)
        is_acct = cust_is_account[cid]
        if source is None:
            if is_acct:
                source = rnd.choices(['ONLINE_CUSTOMER', 'WALK_IN', 'PHONE'], weights=[70, 20, 10])[0]
            else:
                source = rnd.choices(['ONLINE_GUEST', 'WALK_IN', 'PHONE'], weights=[45, 45, 10])[0]

        end_dt = start_dt + dt.timedelta(minutes=dur)
        subtotal = sum(svc_map[s][6] for s in sids)
        has_chem = any(svc_map[s][7] for s in sids)
        chem_ack = bool(has_chem and cust_has_allergy[cid])
        staff_uid = rnd.choice(staff_by_branch[bid])
        bm_uid = bm_by_branch[bid]

        discount_amt = 0
        discount_reason = None
        discount_by = None
        if status == 'COMPLETED' and rnd.random() < 0.08:
            # 8% có voucher (Staff trong trần MIN(30%, 100k), hiếm khi BM duyệt vượt trần)
            max_staff = min((subtotal * 30) // 100, 100000)
            if max_staff >= 20000:
                discount_amt = rnd.choice([20000, 30000, 50000])
                if discount_amt > max_staff:
                    discount_amt = (max_staff // 10000) * 10000
                discount_reason = rnd.choice(DISCOUNT_REASONS)
                discount_by = staff_uid
            elif subtotal >= 50000:
                discount_amt = 20000
                discount_reason = rnd.choice(DISCOUNT_REASONS)
                discount_by = bm_uid

        final_amt = subtotal - discount_amt
        comm_pct = 10 if status == 'COMPLETED' else 0
        comm_amt = (final_amt * 10) // 100 if status == 'COMPLETED' else 0

        created_at = start_dt - dt.timedelta(minutes=rnd.randint(45, 2880)) if source != 'WALK_IN' else start_dt - dt.timedelta(minutes=rnd.randint(5, 20))
        if created_at > NOW and start_dt.date() <= TODAY:
            created_at = NOW - dt.timedelta(minutes=30)
        elif created_at > NOW:
            created_at = NOW - dt.timedelta(hours=rnd.randint(1, 48))

        confirmed_at = created_at + dt.timedelta(minutes=10) if status in ('CONFIRMED', 'CHECKED_IN', 'IN_PROGRESS', 'COMPLETED', 'NO_SHOW') and source != 'WALK_IN' else None
        checked_in_at = start_dt - dt.timedelta(minutes=rnd.randint(3, 12)) if status in ('CHECKED_IN', 'IN_PROGRESS', 'COMPLETED') else None
        completed_at = end_dt + dt.timedelta(minutes=rnd.randint(0, 8)) if status == 'COMPLETED' else None
        cancelled_at = start_dt - dt.timedelta(minutes=rnd.randint(30, 360)) if status == 'CANCELLED' else None
        cancel_reason_id = None
        if status == 'CANCELLED':
            cancel_reason_id = rnd.choices([1, 2, 3, 5, 8], weights=[50, 20, 15, 10, 5])[0]
        elif status == 'NO_SHOW':
            cancel_reason_id = 7

        guest_tok = f'gst_{booking_id:07d}' if source == 'ONLINE_GUEST' else None
        barber_note = rnd.choice(BARBER_NOTES) if (status in ('IN_PROGRESS', 'COMPLETED') and rnd.random() < 0.30) else None
        created_by = staff_uid if source in ('WALK_IN', 'PHONE') else (17 + cid if is_acct else None)
        updated_at = completed_at or cancelled_at or checked_in_at or confirmed_at or created_at
        bcode = f'BK-{start_dt.strftime("%Y%m%d")}-{booking_id:06d}'

        bookings.append((
            booking_id, bcode, None, bid, cid, barber_uid, source, status,
            start_dt, end_dt, dur, subtotal, discount_amt, discount_reason, discount_by,
            final_amt, comm_pct, comm_amt, guest_tok, 0, None, None, None,
            cancel_reason_id, None, barber_note, chem_ack,
            confirmed_at, checked_in_at, completed_at, cancelled_at,
            created_by, created_at, updated_at
        ))

        for s in sids:
            booking_svc_id += 1
            sv = svc_map[s]
            booking_services.append((booking_svc_id, booking_id, s, sv[2], sv[5], sv[6]))

        # Violations trong 90 ngày gần nhất (UPPER_SNAKE_CASE)
        if status == 'NO_SHOW' and (TODAY - start_dt.date()).days <= 90 and len(violations) < 120:
            violation_id += 1
            violations.append((violation_id, cid, booking_id, 'NO_SHOW', False, None, None, None, end_dt))
        elif status == 'CANCELLED' and cancel_reason_id == 3 and (TODAY - start_dt.date()).days <= 90 and len(violations) < 120:
            violation_id += 1
            violations.append((violation_id, cid, booking_id, 'LATE_CANCEL', False, None, None, None, cancelled_at))

        if status == 'COMPLETED':
            completed_count[cid] += 1
            payment_id += 1
            method = 'PAYOS' if rnd.random() < 0.48 else 'CASH'
            pcode = None
            if method == 'PAYOS':
                pcode = payos_code
                payos_code += 1
            payments.append((
                payment_id, bid, booking_id, None, 'BOOKING', method, 'PAID',
                final_amt, pcode, completed_at, staff_uid, completed_at
            ))

            if with_lounge:
                order_id += 1
                pid = rnd.choice(lounge_pids)
                prod = prod_map[pid]
                qty = 1 if rnd.random() < 0.85 else 2
                o_sub = prod[6] * qty
                age18 = bool(prod[8])
                ocode = f'ORD-{completed_at.strftime("%Y%m%d")}-{order_id:06d}'
                orders.append((
                    order_id, ocode, bid, booking_id, staff_uid, cid, 'COMPLETED',
                    age18, o_sub, 0, None, None, o_sub, completed_at
                ))
                order_item_id += 1
                order_items.append((order_item_id, order_id, pid, prod[3], qty, prod[6], prod[7], 'Ít đá' if not age18 else None))
                sold_qty[(bid, pid)] += qty
                inv_tx_id += 1
                inv_txs.append((inv_tx_id, bid, pid, 'SALE', -qty, ocode, 'Bán lẻ Lounge pre-order', staff_uid, completed_at))
                payment_id += 1
                pcode2 = None
                if method == 'PAYOS':
                    pcode2 = payos_code
                    payos_code += 1
                payments.append((
                    payment_id, bid, None, order_id, 'POS', method, 'PAID',
                    o_sub, pcode2, completed_at, staff_uid, completed_at
                ))
        elif with_lounge and status in ('PENDING_CONFIRMATION', 'CONFIRMED', 'CHECKED_IN', 'IN_PROGRESS'):
            order_id += 1
            pid = rnd.choice(lounge_pids)
            prod = prod_map[pid]
            o_sub = prod[6]
            o_status = 'LOUNGE_SERVED' if status == 'IN_PROGRESS' else 'PREORDER_PENDING'
            ocode = f'ORD-{created_at.strftime("%Y%m%d")}-{order_id:06d}'
            orders.append((
                order_id, ocode, bid, booking_id, None, cid, o_status,
                bool(prod[8]), o_sub, 0, None, None, o_sub, created_at
            ))
            order_item_id += 1
            order_items.append((order_item_id, order_id, pid, prod[3], 1, prod[6], prod[7], None))

        return booking_id

    # --- 4A. LỊCH QUÁ KHỨ: chạy lùi từ TODAY - 1 đến khi đủ target_completed_bookings (0 khoảng trống sát hôm nay) ---
    lounge_orders_created = 0
    target_lounge_orders = int(target_pos_payments * 0.35)
    lounge_prob = target_lounge_orders / max(1, target_completed_bookings)
    completed_bookings_count = 0

    cur_date = TODAY - dt.timedelta(days=1)
    earliest_date = cur_date
    while completed_bookings_count < target_completed_bookings:
        earliest_date = cur_date
        for bid in (1, 2):
            for barber_uid, _ in barbers_by_branch[bid]:
                # Ca Sáng: 09:00..13:00 (240p)
                t = dt.datetime.combine(cur_date, dt.time(9, 0))
                end_m = dt.datetime.combine(cur_date, dt.time(13, 0))
                while t < end_m:
                    rem = int((end_m - t).total_seconds() // 60)
                    if rem < 20:
                        break
                    if rnd.random() < 0.35:
                        t += dt.timedelta(minutes=20)
                        continue
                    sids, dur = pick_services_for_barber(barber_uid, rem)
                    st = rnd.choices(['COMPLETED', 'CANCELLED', 'NO_SHOW'], weights=[93, 4.5, 2.5])[0]
                    wl = (st == 'COMPLETED' and rnd.random() < lounge_prob)
                    if st == 'COMPLETED':
                        completed_bookings_count += 1
                    if wl:
                        lounge_orders_created += 1
                    add_booking(bid, barber_uid, t, sids, dur, st, with_lounge=wl)
                    t += dt.timedelta(minutes=dur + rnd.choice([0, 0, 20]))

                # Ca Chiều-Tối: 14:00..21:00 (420p)
                t = dt.datetime.combine(cur_date, dt.time(14, 0))
                end_e = dt.datetime.combine(cur_date, dt.time(21, 0))
                while t < end_e:
                    rem = int((end_e - t).total_seconds() // 60)
                    if rem < 20:
                        break
                    if rnd.random() < 0.40:
                        t += dt.timedelta(minutes=20)
                        continue
                    sids, dur = pick_services_for_barber(barber_uid, rem)
                    st = rnd.choices(['COMPLETED', 'CANCELLED', 'NO_SHOW'], weights=[93, 4.5, 2.5])[0]
                    wl = (st == 'COMPLETED' and rnd.random() < lounge_prob)
                    if st == 'COMPLETED':
                        completed_bookings_count += 1
                    if wl:
                        lounge_orders_created += 1
                    add_booking(bid, barber_uid, t, sids, dur, st, with_lounge=wl)
                    t += dt.timedelta(minutes=dur + rnd.choice([0, 20, 20]))
        cur_date -= dt.timedelta(days=1)

    start_date = earliest_date
    hist_days = max(1, (TODAY - start_date).days)

    # --- 4B. NGÀY HÔM NAY (TODAY, NOW = 14:30): ĐỦ 7 TRẠNG THÁI HỢP LÝ ---
    for bid in (1, 2):
        b_list = [u for u, _ in barbers_by_branch[bid]]
        # Ca sáng (09:00-12:20): COMPLETED hoặc NO_SHOW/CANCELLED
        for idx, b_uid in enumerate(b_list):
            add_booking(bid, b_uid, dt.datetime.combine(TODAY, dt.time(9, 20)), [1], 40, 'COMPLETED', with_lounge=(idx == 0))
            add_booking(bid, b_uid, dt.datetime.combine(TODAY, dt.time(10, 40)), [2], 60, 'COMPLETED' if idx < 4 else 'NO_SHOW')
        # Đang cắt tại NOW=14:30: IN_PROGRESS (14:00-15:00 hoặc 14:20-15:00)
        add_booking(bid, b_list[0], dt.datetime.combine(TODAY, dt.time(14, 0)), [2], 60, 'IN_PROGRESS', with_lounge=True)
        add_booking(bid, b_list[1], dt.datetime.combine(TODAY, dt.time(14, 20)), [1], 40, 'IN_PROGRESS')
        add_booking(bid, b_list[2], dt.datetime.combine(TODAY, dt.time(14, 20)), [4], 40, 'IN_PROGRESS', source='WALK_IN')
        # Khách đã đến quầy chờ: CHECKED_IN (14:40 / 15:00)
        add_booking(bid, b_list[3], dt.datetime.combine(TODAY, dt.time(14, 40)), [1], 40, 'CHECKED_IN', with_lounge=True)
        add_booking(bid, b_list[4], dt.datetime.combine(TODAY, dt.time(15, 0)), [4], 40, 'CHECKED_IN', source='WALK_IN')
        # Chiều tối: CONFIRMED & PENDING_CONFIRMATION
        add_booking(bid, b_list[0], dt.datetime.combine(TODAY, dt.time(16, 0)), [1], 40, 'CONFIRMED', source='PHONE')
        add_booking(bid, b_list[1], dt.datetime.combine(TODAY, dt.time(16, 40)), [2], 60, 'CONFIRMED', with_lounge=True)
        add_booking(bid, b_list[2], dt.datetime.combine(TODAY, dt.time(17, 20)), [1], 40, 'PENDING_CONFIRMATION', source='ONLINE_GUEST')
        add_booking(bid, b_list[3], dt.datetime.combine(TODAY, dt.time(18, 0)), [4], 40, 'PENDING_CONFIRMATION', source='ONLINE_CUSTOMER')
        add_booking(bid, b_list[4], dt.datetime.combine(TODAY, dt.time(19, 0)), [2], 60, 'CONFIRMED')

    # --- 4C. NGÀY TƯƠNG LAI (TODAY + 1 .. TODAY + 7): CHỈ CONFIRMED / PENDING_CONFIRMATION ---
    for d_off in range(1, 8):
        f_date = TODAY + dt.timedelta(days=d_off)
        for bid in (1, 2):
            for b_uid, _ in barbers_by_branch[bid]:
                for h in (10, 15, 18):
                    if rnd.random() < 0.45:
                        st = 'CONFIRMED' if rnd.random() < 0.72 else 'PENDING_CONFIRMATION'
                        add_booking(bid, b_uid, dt.datetime.combine(f_date, dt.time(h, 0)), [1], 40, st, with_lounge=(rnd.random() < 0.15))

    # --- 4D. ĐƠN BÁN LẺ POS ĐỘC LẬP ĐỂ ĐẠT ĐÚNG ~100.000 PAYMENTS ---
    remaining_payments = max(1000, target_payments - len(payments))
    for i in range(remaining_payments):
        bid = 1 if (i % 2 == 0) else 2
        staff_uid = rnd.choice(staff_by_branch[bid])
        cid = pick_customer(bid) if rnd.random() < 0.65 else None
        day_off = rnd.randint(1, hist_days)
        o_dt = dt.datetime.combine(TODAY - dt.timedelta(days=day_off), dt.time(rnd.randint(9, 20), rnd.choice([0, 15, 30, 45])))
        n_items = 1 if rnd.random() < 0.72 else 2
        chosen_pids = rnd.sample(retail_pids, n_items)
        o_sub = 0
        o_lines = []
        for pid in chosen_pids:
            prod = prod_map[pid]
            qty = 1 if rnd.random() < 0.85 else 2
            o_sub += prod[6] * qty
            o_lines.append((pid, prod, qty))

        disc = 0
        disc_r = None
        disc_by = None
        if rnd.random() < 0.05 and o_sub >= 200000:
            disc = 20000
            disc_r = rnd.choice(DISCOUNT_REASONS)
            disc_by = staff_uid
        o_final = o_sub - disc

        order_id += 1
        ocode = f'ORD-{o_dt.strftime("%Y%m%d")}-{order_id:06d}'
        orders.append((
            order_id, ocode, None, None, staff_uid, cid, 'COMPLETED',
            False, o_sub, disc, disc_r, disc_by, o_final, o_dt
        ))
        # Fix BranchId column (index 2) — above had None by mistake! Let's set bid properly:
        orders[-1] = (
            order_id, ocode, bid, None, staff_uid, cid, 'COMPLETED',
            False, o_sub, disc, disc_r, disc_by, o_final, o_dt
        )
        for pid, prod, qty in o_lines:
            order_item_id += 1
            order_items.append((order_item_id, order_id, pid, prod[3], qty, prod[6], prod[7], None))
            sold_qty[(bid, pid)] += qty
            inv_tx_id += 1
            inv_txs.append((inv_tx_id, bid, pid, 'SALE', -qty, ocode, 'Bán lẻ POS tại quầy', staff_uid, o_dt))

        payment_id += 1
        method = 'PAYOS' if rnd.random() < 0.45 else 'CASH'
        pcode = None
        if method == 'PAYOS':
            pcode = payos_code
            payos_code += 1
        payments.append((
            payment_id, bid, None, order_id, 'POS', method, 'PAID',
            o_final, pcode, o_dt, staff_uid, o_dt
        ))

    # Cập nhật CompletedBookingCount chính xác cho từng khách + khóa 3 khách mẫu để test màn Vi phạm
    for c in customers:
        c[6] = completed_count[c[0]]
    for locked_cid in (7, 15, 23):
        if locked_cid <= len(customers):
            customers[locked_cid - 1][7] = NOW + dt.timedelta(days=20)

    # =========================================================================
    # 5. KHO (STOCK_IN KHỚP 100% TỔNG BÁN + TỒN CUỐI) & BRANCH INVENTORIES
    # =========================================================================
    branch_inventories = []
    stock_in_txs = []
    low_stock_pids = {3, 12}  # cố tình để 2 sp tồn thấp (<= 5) để thấy cảnh báo trên UI
    for bid in (1, 2):
        bm_uid = bm_by_branch[bid]
        for pid in prod_map:
            total_sold = sold_qty[(bid, pid)]
            ending_stock = rnd.randint(3, 4) if pid in low_stock_pids else rnd.randint(25, 80)
            total_in = total_sold + ending_stock
            # Chia làm 4 lô nhập định kỳ để sổ cái kho tự nhiên
            parts = [total_in // 4] * 3
            parts.append(total_in - sum(parts))
            for q_idx, qty_in in enumerate(parts):
                if qty_in <= 0:
                    continue
                inv_tx_id += 1
                in_dt = dt.datetime.combine(start_date + dt.timedelta(days=q_idx * (hist_days // 4)), dt.time(8, 30))
                ref = f'IN-CN{bid}-{in_dt.strftime("%Y%m")}-P{pid:02d}'
                stock_in_txs.append((inv_tx_id, bid, pid, 'STOCK_IN', qty_in, ref, 'Nhập kho định kỳ nhà cung cấp', bm_uid, in_dt))
            branch_inventories.append((bid, pid, ending_stock, NOW))

    inv_txs = stock_in_txs + inv_txs

    # =========================================================================
    # 6. LỊCH CA (4 TUẦN GẦN NHẤT), ĐIỂM DANH, NGHỈ PHÉP, ĐỔI CA, BÁO CÁO VI PHẠM, BLOG, THÔNG BÁO
    # =========================================================================
    weekly_rosters = []
    roster_reqs = []
    shift_regs = []
    work_schedules = []
    mgr_attendances = []
    rid = 0
    req_id = 0
    reg_id = 0
    ws_id = 0
    ma_id = 0

    weeks_pub = [MONDAY - dt.timedelta(days=14), MONDAY - dt.timedelta(days=7), MONDAY]
    week_open = MONDAY + dt.timedelta(days=7)

    for bid in (1, 2):
        bm_uid = bm_by_branch[bid]
        team_uids = staff_by_branch[bid] + [u for u, _ in barbers_by_branch[bid]]
        for wk in weeks_pub:
            rid += 1
            deadline = dt.datetime.combine(wk - dt.timedelta(days=2), dt.time(18, 0))
            pub_at = dt.datetime.combine(wk - dt.timedelta(days=1), dt.time(10, 0))
            weekly_rosters.append((rid, bid, wk, deadline, 6, 'PUBLISHED', bm_uid, pub_at, deadline - dt.timedelta(days=3)))
            for d in range(7):
                wd = wk + dt.timedelta(days=d)
                for sid in (1, 2):
                    req_id += 1
                    roster_reqs.append((req_id, rid, wd, sid, 4, 2))
                for u in team_uids:
                    for sid in (1, 2):
                        reg_id += 1
                        shift_regs.append((reg_id, rid, u, wd, sid, deadline - dt.timedelta(hours=5)))
                        ws_id += 1
                        att_at = None
                        att_by = None
                        if wd < TODAY or (wd == TODAY and sid == 1):
                            if rnd.random() < 0.96:
                                att_at = dt.datetime.combine(wd, dt.time(9 if sid == 1 else 14, 5))
                                att_by = bm_uid
                        work_schedules.append((ws_id, bid, rid, u, wd, sid, pub_at, att_at, att_by))
                if wd <= TODAY:
                    ma_id += 1
                    mgr_attendances.append((ma_id, bm_uid, bid, wd, dt.datetime.combine(wd, dt.time(8, 55)), bm_uid))

        # Tuần tới: OPEN cho nhân viên đăng ký
        rid += 1
        deadline = dt.datetime.combine(week_open - dt.timedelta(days=2), dt.time(18, 0))
        weekly_rosters.append((rid, bid, week_open, deadline, 6, 'OPEN', None, None, NOW - dt.timedelta(days=1)))
        for d in range(7):
            wd = week_open + dt.timedelta(days=d)
            for sid in (1, 2):
                req_id += 1
                roster_reqs.append((req_id, rid, wd, sid, 4, 2))

    # LeaveRequests mẫu (chờ duyệt & đã duyệt)
    leave_requests = [
        (1, 1, 11, TODAY + dt.timedelta(days=10), TODAY + dt.timedelta(days=11), 'Việc gia đình', 'PENDING', None, None, None, NOW - dt.timedelta(hours=4)),
        (2, 2, 16, TODAY + dt.timedelta(days=12), TODAY + dt.timedelta(days=12), 'Khám sức khỏe định kỳ', 'PENDING', None, None, None, NOW - dt.timedelta(hours=2)),
    ]

    # CustomerReports mẫu (2 PENDING chờ Admin duyệt + 1 APPROVED)
    customer_reports = [
        (1, 30, None, 1, 4, 'ABUSIVE', 'Khách có lời lẽ thiếu tôn trọng lễ tân tại quầy.', 'PENDING', None, None, None, None, NOW - dt.timedelta(hours=3)),
        (2, 42, None, 2, 6, 'SPAM_BOOKING', 'Đặt lịch liên tục nhiều khung giờ nhưng không nghe máy xác nhận.', 'PENDING', None, None, None, None, NOW - dt.timedelta(hours=1)),
    ]

    # BranchClosures (ngày lễ tương lai xa > 14 ngày để không đụng lịch mở)
    branch_closures = [
        (1, None, TODAY + dt.timedelta(days=30), TODAY + dt.timedelta(days=31), 'Bảo trì hệ thống toàn chuỗi', 1, NOW - dt.timedelta(days=5)),
    ]

    # BlogPosts (PUBLISHED & PENDING)
    blog_posts = [
        (1, 'xu-huong-toc-nam-2026', 'Top 5 kiểu tóc nam lịch lãm dẫn đầu 2026',
         'Gợi ý kiểu tóc theo từng dáng khuôn mặt từ đội ngũ Master Barber.',
         'Nội dung hướng dẫn chọn kiểu tóc Classic, Textured Crop và Side Part phù hợp khí hậu Việt Nam.',
         None, 'PUBLISHED', 8, 1, None, NOW - dt.timedelta(days=10), NOW - dt.timedelta(days=12), NOW - dt.timedelta(days=10)),
        (2, 'bi-quyet-cham-soc-toc-uon', 'Bí quyết giữ nếp tóc uốn bền đẹp suốt 3 tháng',
         'Những lưu ý quan trọng sau khi uốn hóa chất tại Phantom Barber.',
         'Không gội đầu trong 48 giờ đầu, dùng lược răng thưa và tinh dầu Argan mỗi tối.',
         None, 'PUBLISHED', 13, 1, None, NOW - dt.timedelta(days=5), NOW - dt.timedelta(days=7), NOW - dt.timedelta(days=5)),
        (3, 'phantom-lounge-menu-moi', 'Khám phá thực đơn Phantom Lounge mùa lễ hội',
         'Trải nghiệm cắt tóc thư giãn cùng Cocktail cổ điển và Cold Brew.',
         'Bài viết nháp đang chờ Admin duyệt đăng lên trang chủ.',
         None, 'PENDING', 4, None, None, None, NOW - dt.timedelta(hours=6), NOW - dt.timedelta(hours=6)),
    ]

    # Notifications mẫu
    notifications = [
        (1, 1, 'CUSTOMER_REPORT', 'Báo cáo khách vi phạm mới', 'Lễ tân CN Quận 1 vừa gửi báo cáo khách vi phạm chờ duyệt.', 1, False, NOW - dt.timedelta(hours=3)),
        (2, 1, 'CUSTOMER_REPORT', 'Báo cáo khách vi phạm mới', 'Lễ tân CN Thảo Điền vừa gửi báo cáo khách vi phạm chờ duyệt.', 2, False, NOW - dt.timedelta(hours=1)),
        (3, 2, 'LEAVE_REQUEST', 'Đơn xin nghỉ phép mới', 'Barber Phạm Tuấn Đạt vừa gửi đơn xin nghỉ phép.', 1, False, NOW - dt.timedelta(hours=4)),
    ]

    # Cập nhật HandoverNote hôm nay trên Branches (Staff viết, chưa ACK)
    branches[0] = branches[0][:8] + ('Ca sáng đã kiểm kho Lounge đầy đủ, lưu ý 2 lịch 16h khách đặt trước Cocktail.', TODAY, 4, None) + branches[0][12:]
    branches[1] = branches[1][:8] + ('Quầy Thảo Điền hoạt động bình thường, gôm xịt sắp hết cần nhập thêm.', TODAY, 6, None) + branches[1][12:]

    # =========================================================================
    # 7. XUẤT FILE SQL (THEO LÔ 500 DÒNG, GO MỖI 2.000 DÒNG)
    # =========================================================================
    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    with open(args.out, 'w', encoding='utf-8', newline='\n') as f:
        f.write('SET ANSI_NULLS ON;\nSET QUOTED_IDENTIFIER ON;\nSET NOCOUNT ON;\nSET XACT_ABORT ON;\nGO\n\n')
        f.write(f'-- Phantom Barber (PBS) — Dữ liệu mẫu quy mô lớn (sinh tự động bởi tools/gen_sample_data.py)\n')
        f.write(f'-- TODAY={TODAY.isoformat()} NOW={NOW.isoformat()} | 2 chi nhánh | 1 Admin | 2 BM | 4 Staff | 10 Barber | {len(customers)} khách | {len(payments)} Payments\n\n')

        # Branches tạm không ghi HandoverByUserId (do FK vòng sang Users), UPDATE sau khi insert Users
        branches_no_ho = [b[:8] + (None, None, None, None) + b[12:] for b in branches]
        write_table(f, 'Branches',
                    ['BranchId', 'Code', 'Name', 'Address', 'Phone', 'OpenTime', 'CloseTime',
                     'WalkInPausedDate', 'HandoverNote', 'HandoverDate', 'HandoverByUserId', 'HandoverAckByUserId',
                     'IsActive', 'CreatedAt', 'UpdatedAt'],
                    branches_no_ho, identity=True)

        write_table(f, 'Users',
                    ['UserId', 'Role', 'BranchId', 'FullName', 'MobilePhone', 'Email', 'PasswordHash',
                     'AvatarUrl', 'FailedLoginCount', 'LockoutEndAt', 'IsActive', 'CreatedAt', 'UpdatedAt'],
                    users, identity=True)

        for b in branches:
            f.write(f"UPDATE dbo.Branches SET HandoverNote={q(b[8])}, HandoverDate={q(b[9])}, HandoverByUserId={q(b[10])} WHERE BranchId={b[0]};\n")
        f.write('GO\n\n')

        write_table(f, 'BranchClosures',
                    ['ClosureId', 'BranchId', 'ClosureDate', 'ClosureEndDate', 'Reason', 'CreatedByUserId', 'CreatedAt'],
                    branch_closures, identity=True)

        write_table(f, 'Customers',
                    ['CustomerId', 'UserId', 'GuestFullName', 'GuestMobilePhone', 'AllergyTags', 'AllergyNote',
                     'CompletedBookingCount', 'BlockedUntilAt', 'CreatedAt', 'UpdatedAt'],
                    customers, identity=True)

        write_table(f, 'Barbers',
                    ['BarberId', 'TierLevel', 'Bio', 'IsWorking', 'CreatedAt', 'UpdatedAt'],
                    barbers, identity=False)

        write_table(f, 'Services',
                    ['ServiceId', 'CategoryId', 'Name', 'Description', 'ImageUrl', 'DurationMinutes',
                     'Price', 'HasChemical', 'IsActive', 'CreatedAt', 'UpdatedAt'],
                    services, identity=True)

        write_table(f, 'BarberServices', ['BarberId', 'ServiceId'], barber_services, identity=False)

        write_table(f, 'Products',
                    ['ProductId', 'CategoryId', 'Sku', 'Name', 'Description', 'ImageUrl', 'UnitPrice',
                     'CostPrice', 'RequiresAge18', 'IsPreorderable', 'IsActive', 'CreatedAt', 'UpdatedAt'],
                    products, identity=True)

        write_table(f, 'Bookings',
                    ['BookingId', 'BookingCode', 'GroupCode', 'BranchId', 'CustomerId', 'BarberId', 'BookingSource',
                     'Status', 'StartAt', 'EndAt', 'TotalDurationMinutes', 'Subtotal', 'DiscountAmount', 'DiscountReason',
                     'DiscountByUserId', 'FinalAmount', 'CommissionPercentSnapshot', 'CommissionAmount', 'GuestAccessToken',
                     'RescheduleCount', 'RescheduledByUserId', 'RescheduledAt', 'RescheduleReason', 'CancelReasonId',
                     'CustomerNote', 'BarberNote', 'ChemicalAlertAck', 'ConfirmedAt', 'CheckedInAt', 'CompletedAt',
                     'CancelledAt', 'CreatedByUserId', 'CreatedAt', 'UpdatedAt'],
                    bookings, identity=True)

        write_table(f, 'BookingServices',
                    ['BookingServiceId', 'BookingId', 'ServiceId', 'ServiceNameSnapshot', 'DurationMinutesSnapshot', 'UnitPrice'],
                    booking_services, identity=True)

        write_table(f, 'Violations',
                    ['ViolationId', 'CustomerId', 'BookingId', 'ViolationType', 'IsExcused',
                     'ExcusedByUserId', 'ExcusedReason', 'ExcusedAt', 'CreatedAt'],
                    violations, identity=True)

        write_table(f, 'CustomerReports',
                    ['ReportId', 'CustomerId', 'BookingId', 'BranchId', 'ReportedByUserId', 'ReasonCode', 'Note',
                     'Status', 'ReviewedByUserId', 'ReviewNote', 'ReviewedAt', 'ViolationId', 'CreatedAt'],
                    customer_reports, identity=True)

        write_table(f, 'BranchInventories',
                    ['BranchId', 'ProductId', 'StockQuantity', 'UpdatedAt'],
                    branch_inventories, identity=False)

        write_table(f, 'InventoryTransactions',
                    ['TransactionId', 'BranchId', 'ProductId', 'Type', 'QuantityDelta', 'ReferenceCode',
                     'Note', 'PerformedByUserId', 'CreatedAt'],
                    inv_txs, identity=True)

        write_table(f, 'Orders',
                    ['OrderId', 'OrderCode', 'BranchId', 'BookingId', 'StaffUserId', 'CustomerId', 'Status',
                     'Age18Confirmed', 'Subtotal', 'DiscountAmount', 'DiscountReason', 'DiscountByUserId',
                     'FinalAmount', 'CreatedAt'],
                    orders, identity=True)

        write_table(f, 'OrderItems',
                    ['OrderItemId', 'OrderId', 'ProductId', 'ProductNameSnapshot', 'Quantity', 'UnitPrice', 'UnitCost', 'PrepNote'],
                    order_items, identity=True)

        write_table(f, 'Payments',
                    ['PaymentId', 'BranchId', 'BookingId', 'OrderId', 'Purpose', 'Method', 'Status',
                     'Amount', 'PayosOrderCode', 'PaidAt', 'CreatedByUserId', 'CreatedAt'],
                    payments, identity=True)

        write_table(f, 'WeeklyRosters',
                    ['RosterId', 'BranchId', 'WeekStartDate', 'RegistrationDeadline', 'MinShiftsPerStaff',
                     'Status', 'PublishedByUserId', 'PublishedAt', 'CreatedAt'],
                    weekly_rosters, identity=True)

        write_table(f, 'RosterRequirements',
                    ['RequirementId', 'RosterId', 'WorkDate', 'ShiftId', 'RequiredBarbers', 'RequiredStaff'],
                    roster_reqs, identity=True)

        write_table(f, 'ShiftRegistrations',
                    ['RegistrationId', 'RosterId', 'UserId', 'WorkDate', 'ShiftId', 'CreatedAt'],
                    shift_regs, identity=True)

        write_table(f, 'WorkSchedules',
                    ['ScheduleId', 'BranchId', 'RosterId', 'UserId', 'WorkDate', 'ShiftId', 'CreatedAt', 'AttendedAt', 'AttendedByUserId'],
                    work_schedules, identity=True)

        write_table(f, 'ManagerAttendances',
                    ['AttendanceId', 'UserId', 'BranchId', 'WorkDate', 'AttendedAt', 'AttendedByUserId'],
                    mgr_attendances, identity=True)

        write_table(f, 'LeaveRequests',
                    ['LeaveRequestId', 'BranchId', 'UserId', 'StartDate', 'EndDate', 'Reason', 'Status',
                     'ReviewedByUserId', 'ReviewNote', 'ReviewedAt', 'CreatedAt'],
                    leave_requests, identity=True)

        write_table(f, 'BlogPosts',
                    ['PostId', 'Slug', 'Title', 'Summary', 'Content', 'ThumbnailUrl', 'Status',
                     'AuthorUserId', 'ReviewedByUserId', 'RejectReason', 'PublishedAt', 'CreatedAt', 'UpdatedAt'],
                    blog_posts, identity=True)

        write_table(f, 'Notifications',
                    ['NotificationId', 'UserId', 'Type', 'Title', 'Body', 'ReferenceId', 'IsRead', 'CreatedAt'],
                    notifications, identity=True)

    size_mb = os.path.getsize(args.out) / (1024 * 1024)
    print(f'Generated {args.out} ({size_mb:.2f} MB)')
    print(f'Branches={len(branches)}, Users={len(users)} (1 Admin, 2 BM, 4 Staff, 10 Barber, {acct_customers} Customer), Customers={len(customers)}')
    print(f'Bookings={len(bookings)}, BookingServices={len(booking_services)}, Orders={len(orders)}, OrderItems={len(order_items)}')
    print(f'Payments={len(payments)} (BOOKING={sum(1 for p in payments if p[4]=="BOOKING")}, POS={sum(1 for p in payments if p[4]=="POS")})')
    print(f'InventoryTransactions={len(inv_txs)}, WorkSchedules={len(work_schedules)}, Violations={len(violations)}')


if __name__ == '__main__':
    main()
