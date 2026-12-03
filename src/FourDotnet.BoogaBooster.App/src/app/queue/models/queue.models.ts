/**
 * Raw wire shape of one person in a queued group (backend `PersonDto`).
 * `happiness` already has the queue wait applied; all moods are within [0, 100].
 */
export interface QueuePersonDto {
  readonly number: number;
  readonly name: string;
  readonly weightInKilograms: number;
  readonly happiness: number;
  readonly preferredRideIntensity: number;
  readonly nausea: number;
}

/** Raw wire shape of a queued group (backend `QueuedGroupDto`). */
export interface QueuedGroupDto {
  readonly groupId: string;
  readonly people: readonly QueuePersonDto[];
}

/**
 * Raw wire shape returned by `GET /rides/{rideId}/queue`. `groups` is not
 * modelled by the UI. `averageHappiness` is `null` for an empty queue and may
 * be absent from an older server; {@link toQueueStatus} maps both to `null`.
 */
export interface QueueStatusDto {
  readonly rideId: string;
  readonly groupCount: number;
  readonly peopleWaiting: number;
  readonly singleRidersWaiting: number;
  readonly groups?: readonly QueuedGroupDto[];
  readonly averageHappiness?: number | null;
}

/** Normalized queue status used across the UI. */
export interface QueueStatus {
  readonly groupCount: number;
  readonly peopleWaiting: number;
  readonly singleRidersWaiting: number;
  /** Mean current happiness (0–100) of everyone waiting; `null` when no data. */
  readonly averageHappiness: number | null;
}

/** Projects the raw server DTO onto the normalized {@link QueueStatus}. */
export function toQueueStatus(dto: QueueStatusDto): QueueStatus {
  return {
    groupCount: dto.groupCount,
    peopleWaiting: dto.peopleWaiting,
    singleRidersWaiting: dto.singleRidersWaiting,
    averageHappiness: dto.averageHappiness ?? null,
  };
}

/** Picks the singular or plural noun for a count (irregular plurals via `plural`). */
export function pluralize(
  count: number,
  singular: string,
  plural: string = `${singular}s`,
): string {
  return count === 1 ? singular : plural;
}

/** A one-line, worded summary of the queue for a live region. */
export function summaryText(queue: QueueStatus | null): string {
  if (!queue) {
    return 'Queue status is unavailable.';
  }
  const groups = `${queue.groupCount} ${pluralize(queue.groupCount, 'group')} queued`;
  const people = `${queue.peopleWaiting} ${pluralize(queue.peopleWaiting, 'person', 'people')} waiting`;
  const singles = `${queue.singleRidersWaiting} ${pluralize(queue.singleRidersWaiting, 'single rider')}`;
  return `${groups}, ${people}, ${singles}.`;
}
