import { useEffect, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useSearchParams } from 'react-router-dom';
import { getBranchBarbers, getPublicBootstrap, getPublicProducts } from '../../api/catalog.api';
import { createBooking, getMyBookings, queryBookingSlots } from '../../api/bookings.api';
import { getErrorMessage } from '../../api/client';
import { useAuth } from '../../hooks/useAuth';
import type { CreateBookingResponse, RefreshmentItemRequest, SeatRequest } from '../../types/bookings';

export interface RefreshmentPick {
  quantity: number;
  prepNote: string;
}

function toIsoDate(d: Date): string {
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, '0');
  const day = String(d.getDate()).padStart(2, '0');
  return `${y}-${m}-${day}`;
}

export function useBookingPage() {
  const [searchParams] = useSearchParams();
  const queryClient = useQueryClient();
  const { user } = useAuth();
  const isCustomer = user?.role === 'CUSTOMER';
  // STAFF đặt hộ khách gọi tổng đài (nguồn PHONE, vào thẳng CONFIRMED)
  const isStaff = user?.role === 'STAFF';

  const initServiceId = Number(searchParams.get('serviceId') ?? 0) || null;
  const initBranchId = (isStaff ? user?.branchId : Number(searchParams.get('branchId') ?? 0)) || null;
  const rebookId = Number(searchParams.get('rebook') ?? 0) || null;

  const bootstrapQ = useQuery({
    queryKey: ['public-bootstrap'],
    queryFn: () => getPublicBootstrap(false),
    staleTime: 60_000,
  });

  const branches = useMemo(() => bootstrapQ.data?.branches ?? [], [bootstrapQ.data]);
  const serviceCategories = useMemo(
    () => (bootstrapQ.data?.categories ?? []).filter((c) => c.type === 'SERVICE'),
    [bootstrapQ.data],
  );
  const services = useMemo(() => bootstrapQ.data?.services ?? [], [bootstrapQ.data]);
  const cfg = bootstrapQ.data?.bookingConfig ?? {};
  const maxGroupSize = Number(cfg.MAX_GROUP_SIZE ?? 3) || 3;
  const maxAdvanceDays = Number(cfg.MAX_ADVANCE_BOOKING_DAYS ?? 14) || 14;
  const maxCocktailsPerGuest = Number(cfg.MAX_COCKTAILS_PER_GUEST ?? 2) || 2;
  const maxLoungeItems = Number(cfg.MAX_LOUNGE_ITEMS_PER_BOOKING ?? 5) || 5;

  const [branchId, setBranchId] = useState<number>(initBranchId ?? 0);
  const [date, setDate] = useState<string>(() => toIsoDate(new Date()));
  const [seats, setSeats] = useState<SeatRequest[]>(() => [
    { serviceIds: initServiceId ? [initServiceId] : [], barberId: null },
  ]);
  const [activeSeatIdx, setActiveSeatIdx] = useState(0);
  const [selectedStartAt, setSelectedStartAt] = useState<string | null>(null);

  const [refreshments, setRefreshments] = useState<Record<number, RefreshmentPick>>({});
  const [confirmAge18, setConfirmAge18] = useState(false);

  const [fullName, setFullName] = useState('');
  const [mobilePhone, setMobilePhone] = useState('');
  const [customerNote, setCustomerNote] = useState('');
  const [allergyTags, setAllergyTags] = useState('');
  const [allergyNote, setAllergyNote] = useState('');
  const [chemicalAlertAck, setChemicalAlertAck] = useState(false);
  const [editingFastTrack, setEditingFastTrack] = useState(false);
  const [turnstileToken, setTurnstileToken] = useState<string | null>(null);
  const [turnstileResetKey, setTurnstileResetKey] = useState(0);
  const [honeypot, setHoneypot] = useState('');
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [createdResult, setCreatedResult] = useState<CreateBookingResponse | null>(null);

  // Default branch selection
  useEffect(() => {
    if (!branchId && branches.length > 0) {
      setBranchId(branches[0].branchId);
    }
  }, [branchId, branches]);

  // Fast-Track auto-fill for returning CUSTOMER
  useEffect(() => {
    if (isCustomer && user) {
      setFullName(user.fullName);
      setMobilePhone(user.mobilePhone);
      setAllergyTags(user.allergyTags ?? '');
      setAllergyNote(user.allergyNote ?? '');
    }
  }, [isCustomer, user]);

  // Guest F5 active booking banner (BOOK-03)
  const guestOpenQ = useQuery({
    queryKey: ['guest-active-bookings'],
    queryFn: () => getMyBookings({ page: 1, pageSize: 5 }),
    enabled: !isCustomer && !isStaff,
  });

  // Re-book prefill (?rebook=<bookingId>)
  const rebookQ = useQuery({
    queryKey: ['rebook-source', rebookId],
    queryFn: () => getMyBookings({ bookingId: rebookId! }),
    enabled: isCustomer && !!rebookId,
  });

  useEffect(() => {
    const src = rebookQ.data?.items?.[0];
    if (!src) return;
    setBranchId(src.branchId);
    setSeats([{ serviceIds: src.services.map((s) => s.serviceId), barberId: src.barberId }]);
  }, [rebookQ.data]);

  const barbersQ = useQuery({
    queryKey: ['branch-barbers', branchId],
    queryFn: () => getBranchBarbers(branchId),
    enabled: branchId > 0,
  });

  const loungeQ = useQuery({
    queryKey: ['lounge-preorder-products', branchId],
    queryFn: () => getPublicProducts({ branchId, preorderable: true, page: 1, pageSize: 100 }),
    enabled: branchId > 0,
  });

  const barbers = useMemo(() => barbersQ.data ?? [], [barbersQ.data]);

  const seatsReady = branchId > 0 && seats.every((s) => s.serviceIds.length > 0);

  // Shortest fallback service per seat so Step 2 can query real slots before Step 3 services are picked
  const slotQuerySeats = useMemo<SeatRequest[]>(() => {
    if (services.length === 0) return seats;
    const sortedByDur = [...services].sort((a, b) => a.durationMinutes - b.durationMinutes);
    return seats.map((s) => {
      if (s.serviceIds.length > 0) return s;
      if (s.barberId !== null) {
        const b = barbers.find((x) => x.barberId === s.barberId);
        const match = b ? sortedByDur.find((svc) => b.serviceIds.includes(svc.serviceId)) : null;
        if (match) return { ...s, serviceIds: [match.serviceId] };
      }
      return { ...s, serviceIds: [sortedByDur[0].serviceId] };
    });
  }, [seats, services, barbers]);

  const canQuerySlots = branchId > 0 && slotQuerySeats.every((s) => s.serviceIds.length > 0);
  const slotsQ = useQuery({
    queryKey: ['booking-slots', branchId, date, slotQuerySeats],
    queryFn: () =>
      queryBookingSlots({
        branchId,
        date,
        seats: slotQuerySeats,
      }),
    enabled: canQuerySlots,
  });

  const selectSlot = (startAt: string) => {
    setErrorMsg(null);
    setSelectedStartAt(startAt);
  };

  // Re-check that the Step 2 selectedStartAt still has an eligible barber for the chosen services
  const selectedSlotInfo = useMemo(() => {
    if (!selectedStartAt || !slotsQ.data) return null;
    return slotsQ.data.slots.find((s) => s.startAt === selectedStartAt) ?? null;
  }, [selectedStartAt, slotsQ.data]);

  const slotConflictForServices = Boolean(
    seatsReady && selectedStartAt && !slotsQ.isFetching && selectedSlotInfo && !selectedSlotInfo.available,
  );

  const submitMutation = useMutation({
    mutationFn: () => {
      const refreshmentList: RefreshmentItemRequest[] = Object.entries(refreshments)
        .filter(([, p]) => p.quantity > 0)
        .map(([pid, p]) => ({
          productId: Number(pid),
          quantity: p.quantity,
          prepNote: p.prepNote.trim() || null,
        }));

      return createBooking({
        branchId,
        startAt: selectedStartAt!,
        seats,
        fullName: isCustomer ? null : fullName.trim(),
        mobilePhone: isCustomer ? null : mobilePhone.trim(),
        customerNote: customerNote.trim() || null,
        turnstileToken: !isCustomer && !isStaff ? (turnstileToken ?? null) : null,
        honeypot: honeypot || null,
        refreshments: refreshmentList.length > 0 ? refreshmentList : null,
        confirmAge18,
        allergyTags: allergyTags.trim(),
        allergyNote: allergyNote.trim(),
        chemicalAlertAck,
      });
    },
    onSuccess: (res) => {
      setErrorMsg(null);
      setCreatedResult(res);
      void queryClient.invalidateQueries({ queryKey: ['my-bookings'] });
      void queryClient.invalidateQueries({ queryKey: ['guest-active-bookings'] });
    },
    onError: (err) => {
      setErrorMsg(getErrorMessage(err));
      setTurnstileResetKey((k) => k + 1);
    },
  });

  const serviceMap = useMemo(() => new Map(services.map((s) => [s.serviceId, s])), [services]);
  const loungeItems = useMemo(() => loungeQ.data?.items ?? [], [loungeQ.data]);
  const loungeMap = useMemo(() => new Map(loungeItems.map((p) => [p.productId, p])), [loungeItems]);

  const serviceSubtotal = useMemo(
    () => seats.reduce((sum, s) => sum + s.serviceIds.reduce((a, id) => a + (serviceMap.get(id)?.price ?? 0), 0), 0),
    [seats, serviceMap],
  );

  const { loungeSubtotal, totalLoungeQty, totalCocktailQty } = useMemo(() => {
    let sub = 0;
    let qty = 0;
    let ckt = 0;
    for (const [pid, pick] of Object.entries(refreshments)) {
      if (pick.quantity <= 0) continue;
      const prod = loungeMap.get(Number(pid));
      if (!prod) continue;
      sub += prod.unitPrice * pick.quantity;
      qty += pick.quantity;
      if (prod.requiresAge18) ckt += pick.quantity;
    }
    return { loungeSubtotal: sub, totalLoungeQty: qty, totalCocktailQty: ckt };
  }, [refreshments, loungeMap]);

  const hasChemicalService = useMemo(
    () => seats.some((s) => s.serviceIds.some((id) => serviceMap.get(id)?.hasChemical)),
    [seats, serviceMap],
  );
  const hasAllergy = allergyTags.trim().length > 0 || allergyNote.trim().length > 0;
  const needsChemicalAck = hasChemicalService && hasAllergy;

  const updateBranch = (nextId: number) => {
    setSelectedStartAt(null);
    setBranchId(nextId);
    setSeats((prev) => prev.map((s) => ({ ...s, barberId: null })));
    setRefreshments({});
  };

  const updateDate = (nextDate: string) => {
    setSelectedStartAt(null);
    setDate(nextDate);
  };

  const toggleService = (seatIdx: number, serviceId: number) => {
    // Keep selectedStartAt chosen in Step 2; slotConflictForServices re-validates with the new duration
    setSeats((prev) =>
      prev.map((s, i) => {
        if (i !== seatIdx) return s;
        const exists = s.serviceIds.includes(serviceId);
        const nextServiceIds = exists ? s.serviceIds.filter((id) => id !== serviceId) : [...s.serviceIds, serviceId];
        return {
          ...s,
          serviceIds: nextServiceIds,
        };
      }),
    );
  };

  const setSeatBarber = (seatIdx: number, barberId: number | null) => {
    setSelectedStartAt(null);
    setSeats((prev) =>
      prev.map((s, i) => {
        if (i !== seatIdx) return s;
        let nextServiceIds = s.serviceIds;
        if (barberId !== null && s.serviceIds.length > 0) {
          const b = barbers.find((x) => x.barberId === barberId);
          if (b) {
            nextServiceIds = s.serviceIds.filter((id) => b.serviceIds.includes(id));
          }
        }
        return { ...s, barberId, serviceIds: nextServiceIds };
      }),
    );
  };

  const addSeat = () => {
    if (seats.length >= maxGroupSize) return;
    setSelectedStartAt(null);
    setSeats((prev) => [...prev, { serviceIds: [], barberId: null }]);
    setActiveSeatIdx(seats.length);
  };

  const removeSeat = (idx: number) => {
    if (seats.length <= 1) return;
    setSelectedStartAt(null);
    setSeats((prev) => prev.filter((_, i) => i !== idx));
    setActiveSeatIdx(0);
  };

  const setRefreshmentQty = (productId: number, delta: number) => {
    setRefreshments((prev) => {
      const cur = prev[productId] ?? { quantity: 0, prepNote: '' };
      const nextQty = Math.max(0, cur.quantity + delta);
      if (nextQty === 0) {
        const copy = { ...prev };
        delete copy[productId];
        return copy;
      }
      return { ...prev, [productId]: { ...cur, quantity: nextQty } };
    });
  };

  const setRefreshmentNote = (productId: number, prepNote: string) => {
    setRefreshments((prev) => ({
      ...prev,
      [productId]: { quantity: prev[productId]?.quantity ?? 1, prepNote },
    }));
  };

  const minDate = toIsoDate(new Date());
  const maxDate = toIsoDate(new Date(Date.now() + maxAdvanceDays * 86_400_000));

  return {
    user,
    isCustomer,
    isStaff,
    bootstrapLoading: bootstrapQ.isLoading,
    branches,
    serviceCategories,
    services,
    serviceMap,
    barbers,
    loungeItems,
    guestOpenBookings: (guestOpenQ.data?.items ?? []).filter((b) =>
      ['PENDING_CONFIRMATION', 'CONFIRMED', 'CHECKED_IN', 'IN_PROGRESS'].includes(b.status),
    ),
    branchId,
    updateBranch,
    date,
    updateDate,
    minDate,
    maxDate,
    maxAdvanceDays,
    seats,
    activeSeatIdx,
    setActiveSeatIdx,
    toggleService,
    setSeatBarber,
    addSeat,
    removeSeat,
    maxGroupSize,
    slotsData: slotsQ.data,
    slotsLoading: slotsQ.isLoading,
    selectedSlotInfo,
    slotConflictForServices,
    selectedStartAt,
    selectSlot,
    refreshments,
    setRefreshmentQty,
    setRefreshmentNote,
    confirmAge18,
    setConfirmAge18,
    maxCocktailsPerGuest,
    maxLoungeItems,
    totalLoungeQty,
    totalCocktailQty,
    serviceSubtotal,
    loungeSubtotal,
    estimatedTotal: serviceSubtotal + loungeSubtotal,
    fullName,
    setFullName,
    mobilePhone,
    setMobilePhone,
    customerNote,
    setCustomerNote,
    allergyTags,
    setAllergyTags,
    allergyNote,
    setAllergyNote,
    chemicalAlertAck,
    setChemicalAlertAck,
    needsChemicalAck,
    editingFastTrack,
    setEditingFastTrack,
    honeypot,
    setHoneypot,
    turnstileToken,
    setTurnstileToken,
    turnstileResetKey,
    errorMsg,
    createdResult,
    submitting: submitMutation.isPending,
    submitBooking: () => submitMutation.mutate(),
  };
}
