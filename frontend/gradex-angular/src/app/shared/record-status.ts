import { Component, Pipe, PipeTransform, computed, input } from '@angular/core';
import { Scheduled } from '../core/api/academic.models';
import { StatusChip, Tone } from './status-chip';

export const DATE = 'd MMM y';

const STATUSES: Record<string, { label: string; tone: Tone }> = {
  active: { label: 'Active', tone: 'good' }, inactive: { label: 'Inactive', tone: 'neutral' },
  draft: { label: 'Draft', tone: 'warn' }, submitted: { label: 'Waiting for approval', tone: 'info' }, approved: { label: 'Approved', tone: 'good' }, superseded: { label: 'Replaced', tone: 'neutral' },
  scheduled: { label: 'Scheduled', tone: 'info' }, inProgress: { label: 'Active', tone: 'good' }, completed: { label: 'Completed', tone: 'neutral' },
  cancelled: { label: 'Cancelled', tone: 'bad' }, registered: { label: 'Registered', tone: 'good' }, notRegistered: { label: 'Not registered', tone: 'neutral' },
  assigned: { label: 'Assigned', tone: 'info' }, open: { label: 'Open', tone: 'good' }, closed: { label: 'Closed', tone: 'neutral' },
  queued: { label: 'Waiting to be read', tone: 'neutral' }, processing: { label: 'Reading', tone: 'info' }, needsReview: { label: 'Ready for review', tone: 'warn' },
  failed: { label: 'Could not be read', tone: 'bad' }, verified: { label: 'Saved', tone: 'good' }, discarded: { label: 'Discarded', tone: 'neutral' },
  notImported: { label: 'Not imported', tone: 'bad' }, added: { label: 'Added', tone: 'good' }, updated: { label: 'Updated', tone: 'info' }, unchanged: { label: 'Unchanged', tone: 'neutral' },
};

export function statusLabel(status: string): string { return STATUSES[status]?.label ?? status; }

/** Status chip for any record status the API returns. */
@Component({
  selector: 'gx-record-status',
  imports: [StatusChip],
  template: `<gx-status [tone]="tone()">{{ label() }}</gx-status>`,
})
export class RecordStatus {
  readonly status = input.required<string>();
  protected readonly tone = computed<Tone>(() => STATUSES[this.status()]?.tone ?? 'neutral');
  protected readonly label = computed(() => statusLabel(this.status()));
}

/** "09:00:00" and 180 minutes become "9:00 AM to 12:00 PM". */
export function examTime({ startTime, durationMinutes }: Scheduled): string {
  if (!startTime) return '';
  const [hours, minutes] = startTime.split(':').map(Number);
  const format = (total: number) => `${Math.floor(total / 60) % 12 || 12}:${String(total % 60).padStart(2, '0')} ${Math.floor(total / 60) % 24 < 12 ? 'AM' : 'PM'}`;
  const start = hours * 60 + minutes;
  return `${format(start)} to ${format(start + durationMinutes)}`;
}

@Pipe({ name: 'examTime' })
export class ExamTimePipe implements PipeTransform {
  transform(schedule: Scheduled): string { return examTime(schedule); }
}
