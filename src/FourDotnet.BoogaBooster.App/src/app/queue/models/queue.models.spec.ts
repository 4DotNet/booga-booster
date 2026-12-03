import { pluralize, summaryText, toQueueStatus } from './queue.models';

describe('queue.models', () => {
  it('maps a raw DTO onto the normalized queue status', () => {
    const queue = toQueueStatus({
      rideId: '11111111-1111-1111-1111-111111111111',
      groupCount: 12,
      peopleWaiting: 34,
    });

    expect(queue).toEqual({ groupCount: 12, peopleWaiting: 34, averageHappiness: null });
  });

  it('maps a present average happiness through unchanged', () => {
    const queue = toQueueStatus({
      rideId: '11111111-1111-1111-1111-111111111111',
      groupCount: 1,
      peopleWaiting: 2,
      groups: [
        {
          groupId: '22222222-2222-2222-2222-222222222222',
          people: [
            {
              number: 1,
              name: 'A',
              weightInKilograms: 70,
              happiness: 72.4,
              preferredRideIntensity: 80,
              nausea: 0,
            },
          ],
        },
      ],
      averageHappiness: 72.4,
    });

    expect(queue.averageHappiness).toBe(72.4);
  });

  it('maps an explicit null average happiness to null', () => {
    const queue = toQueueStatus({
      rideId: '11111111-1111-1111-1111-111111111111',
      groupCount: 0,
      peopleWaiting: 0,
      averageHappiness: null,
    });

    expect(queue.averageHappiness).toBeNull();
  });

  describe('pluralize', () => {
    it('uses the singular for a count of one', () => {
      expect(pluralize(1, 'group')).toBe('group');
      expect(pluralize(1, 'person', 'people')).toBe('person');
    });

    it('uses the plural otherwise', () => {
      expect(pluralize(0, 'group')).toBe('groups');
      expect(pluralize(12, 'group')).toBe('groups');
      expect(pluralize(34, 'person', 'people')).toBe('people');
    });
  });

  describe('summaryText', () => {
    it('reports unavailable with no queue status', () => {
      expect(summaryText(null)).toBe('Queue status is unavailable.');
    });

    it('summarizes groups and people, pluralized', () => {
      expect(summaryText({ groupCount: 12, peopleWaiting: 34, averageHappiness: null })).toBe(
        '12 groups queued, 34 people waiting.',
      );
      expect(summaryText({ groupCount: 1, peopleWaiting: 1, averageHappiness: null })).toBe(
        '1 group queued, 1 person waiting.',
      );
    });
  });
});
