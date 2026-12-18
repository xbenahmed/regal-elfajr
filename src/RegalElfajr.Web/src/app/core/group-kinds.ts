/** Group kinds and their Arabic labels (plan M3 Task 12). Order is the order the pickers show. */

import type { GroupKind, SelfGroupKind } from './models';

export const GROUP_KINDS: readonly GroupKind[] = ['mosque', 'friends', 'area', 'other'];
export const SELF_GROUP_KINDS: readonly SelfGroupKind[] = ['friends', 'mosque', 'area'];

export const GROUP_KIND_LABELS: Record<GroupKind, string> = {
  mosque: 'مسجد',
  friends: 'شلة',
  area: 'منطقة',
  other: 'أخرى',
};
