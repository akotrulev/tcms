import { describe, expect, it } from 'vitest'
import { aBurnUpReport, aReportSufficiency } from '../../test/fixtures'
import { burnUpCsv } from './exportCsv'

describe('burnUpCsv', () => {
  it('names the done column “in_the_release”, matching the figure’s label', () => {
    const lines = burnUpCsv(aBurnUpReport()).split('\n')

    expect(lines).toContain('date,in_the_release,total_scope')
    expect(lines).toContain('2026-09-02,21,27')
    expect(lines.some((line) => line.includes('21 of 27 counted issues in the release'))).toBe(true)
    expect(lines.join('\n')).not.toMatch(/\bdone\b/)
  })

  it('keeps the server’s insufficiency sentence in the file', () => {
    const csv = burnUpCsv(
      aBurnUpReport({
        points: [],
        sufficiency: aReportSufficiency({ sufficient: false, reason: 'No issue is targeting this release yet.' }),
      }),
    )

    expect(csv).toContain('# Not enough data: No issue is targeting this release yet.')
  })
})
