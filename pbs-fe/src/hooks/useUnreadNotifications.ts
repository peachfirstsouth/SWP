import { useQuery } from '@tanstack/react-query';
import { getNotifications } from '../api/content.api';

// Số thông báo chưa đọc cho mục "Thông báo" trên đầu menu console.
// Dùng chung query key ['notifications'] với NotificationsPage: đánh dấu đã đọc ở đó thì số trên menu tự cập nhật.
export function useUnreadNotifications(enabled: boolean) {
  const q = useQuery({
    queryKey: ['notifications'],
    queryFn: () => getNotifications(50),
    enabled,
    refetchInterval: 60_000,
    refetchOnWindowFocus: true,
  });
  return q.data?.unreadCount ?? 0;
}
