export interface RosterShiftDto {
  shiftId: number;
  name: string;
  startTime: string;
  endTime: string;
  isActive: boolean;
}

export interface RosterRequirementDto {
  requirementId: number;
  workDate: string;
  shiftId: number;
  requiredBarbers: number;
  requiredStaff: number;
}

export interface ShiftRegistrationDto {
  registrationId: number;
  userId: number;
  fullName: string;
  role: string;
  workDate: string;
  shiftId: number;
}

export interface WeeklyRosterDto {
  rosterId: number;
  branchId: number;
  branchName: string;
  weekStartDate: string;
  registrationDeadline: string;
  minShiftsPerStaff: number;
  status: 'OPEN' | 'PUBLISHED';
  publishedByUserId: number | null;
  publishedAt: string | null;
  requirements: RosterRequirementDto[];
  registrations: ShiftRegistrationDto[];
}

export interface WorkScheduleDto {
  scheduleId: number;
  branchId: number;
  rosterId: number | null;
  userId: number;
  fullName: string;
  role: string;
  workDate: string;
  shiftId: number;
  shiftName: string;
  startTime: string;
  endTime: string;
  attendedAt: string | null;
  attendedByName: string | null;
}

export interface ShiftSwapDto {
  swapId: number;
  branchId: number;
  requesterUserId: number;
  requesterName: string;
  requesterRole: string;
  targetUserId: number;
  targetName: string;
  fromScheduleId: number;
  fromDate: string;
  fromShiftName: string;
  toScheduleId: number;
  toDate: string;
  toShiftName: string;
  status: 'PENDING_PEER' | 'PENDING_MANAGER' | 'APPROVED' | 'REJECTED' | 'CANCELLED';
  reason: string | null;
  reviewedByUserId: number | null;
  createdAt: string;
}

export interface LeaveRequestDto {
  leaveRequestId: number;
  branchId: number;
  branchName: string;
  userId: number;
  fullName: string;
  role: string;
  startDate: string;
  endDate: string;
  reason: string;
  status: 'PENDING' | 'APPROVED' | 'REJECTED' | 'WITHDRAWN';
  reviewedByUserId: number | null;
  reviewNote: string | null;
  reviewedAt: string | null;
  createdAt: string;
}

export interface BlogManageDto {
  postId: number;
  slug: string;
  title: string;
  summary: string | null;
  content: string;
  thumbnailUrl: string | null;
  status: 'DRAFT' | 'PENDING' | 'PUBLISHED' | 'REJECTED';
  authorUserId: number;
  authorName: string;
  reviewedByUserId: number | null;
  rejectReason: string | null;
  publishedAt: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface NotificationDto {
  notificationId: number;
  type: string;
  title: string;
  body: string;
  referenceId: number | null;
  isRead: boolean;
  createdAt: string;
}

export interface NotificationsListResponse {
  items: NotificationDto[];
  unreadCount: number;
}

export interface ManagerAttendanceDto {
  userId: number;
  fullName: string;
  branchId: number;
  branchName: string;
  workDate: string;
  attendedAt: string | null;
  attendedByName: string | null;
}
