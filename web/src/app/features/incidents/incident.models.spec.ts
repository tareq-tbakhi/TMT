import { parseRouterOutput } from './incident.models';

describe('parseRouterOutput', () => {
  it('reads the router output', () => {
    const output = parseRouterOutput('{"governorate":"nablus","routes":[{"capability":"FireAndRescue","candidates":[]}]}');
    expect(output.governorate).toBe('nablus');
    expect(output.routes?.[0].capability).toBe('FireAndRescue');
  });

  it('gives an empty result for broken or non-object JSON', () => {
    expect(parseRouterOutput('not json')).toEqual({});
    expect(parseRouterOutput('null')).toEqual({});
    expect(parseRouterOutput('42')).toEqual({});
  });
});
