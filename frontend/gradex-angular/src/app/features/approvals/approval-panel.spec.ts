import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { DocumentEventType, DocumentHistory, DocumentStatus } from '../../core/api/academic.models';
import { ApprovalsApi } from '../../core/api/academic.services';
import { ApprovalPanel } from './approval-panel';

describe('ApprovalPanel', () => {
  async function show(status: DocumentStatus, options: { own?: boolean; events?: DocumentEventType[]; inputs?: Record<string, unknown> } = {}) {
    const events = (options.events ?? ['created']).map((type, i) => ({ id: 100 - i, type, userName: 'Sana Iqbal', occurredAt: '2027-01-05T09:00:00Z', description: type, comment: type === 'rejected' ? 'State the units.' : null }));
    const history: DocumentHistory = { isOwnWork: options.own ?? false, events };
    TestBed.configureTestingModule({ providers: [{ provide: ApprovalsApi, useValue: { history: () => of(history) } }] });
    const fixture = TestBed.createComponent(ApprovalPanel);
    const inputs = { path: 'rubrics', name: 'marking rubric', canManage: true, canApprove: true, document: { id: 1, versionNumber: 1, status, rowVersion: 'AA' }, ...options.inputs };
    for (const [key, value] of Object.entries(inputs)) fixture.componentRef.setInput(key, value);
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    return { text: host.textContent!, button: (label: string) => [...host.querySelectorAll('button')].find(b => b.textContent!.includes(label)) };
  }

  it('never offers a decision to someone who worked on the version', async () => {
    const own = await show('submitted', { own: true });
    expect(own.button('Approve')).toBeUndefined();
    expect(own.button('Reject')).toBeUndefined();
    expect(own.button('Withdraw')).toBeDefined();
    expect(own.text).toContain('another person must review it');
  });

  it('lets another authorised person decide', async () => {
    const other = await show('submitted');
    expect(other.button('Approve')).toBeDefined();
    expect(other.button('Reject')).toBeDefined();
  });

  it('hides decisions from users without the approval permission', async () => {
    const view = await show('submitted', { inputs: { canApprove: false } });
    expect(view.button('Approve')).toBeUndefined();
  });

  it('explains why a draft cannot be submitted, and never offers to approve it', async () => {
    const draft = await show('draft', { inputs: { blocked: '2 questions are incomplete.' } });
    expect(draft.button('Submit')!.disabled).toBe(true);
    expect(draft.text).toContain('2 questions are incomplete.');
    expect(draft.button('Approve')).toBeUndefined();
  });

  it('shows the rejection until the version is submitted again', async () => {
    expect((await show('draft', { events: ['edited', 'rejected', 'submitted', 'created'] })).text).toContain('Rejected by Sana Iqbal');
    TestBed.resetTestingModule();
    expect((await show('draft', { events: ['withdrawn', 'submitted', 'rejected'] })).text).not.toContain('Rejected by');
  });
});
