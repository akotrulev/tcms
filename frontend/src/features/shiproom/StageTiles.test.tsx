import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { ProofIssue } from '../../api/types'
import { aProofIssue, aReleaseProof } from '../../test/fixtures'
import { drivingAFailedRead } from '../../test/renderFailures'
import { StageTiles } from './StageTiles'
import { PROOF, renderAt } from './testSupport'

function serving(issues: ProofIssue[]) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (/^\/releases\/rel1\/proof$/.test(path)) return aReleaseProof({ ...PROOF, issues })
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
}

const mount = () => renderAt(<StageTiles releaseId="rel1" />)
const tile = (stage: string) => screen.getByTestId(`ShipRoom.Stages.${stage}`)

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('StageTiles', () => {
  it('puts each story in one stage and links the Board', async () => {
    serving(PROOF.issues)

    mount()

    await screen.findByTestId('ShipRoom.Stages')
    expect(tile('TO_DO')).toHaveTextContent('WEB-5')
    expect(tile('WORKING')).toHaveTextContent('WEB-3')
    expect(tile('IN_REVIEW')).toHaveTextContent('1 still to test')
    expect(tile('IN_RELEASE')).toHaveTextContent('1 proven')
    expect(tile('IN_RELEASE')).toHaveTextContent('In release2WEB-1WEB-4')
    expect(tile('TO_DO')).toHaveAttribute('href', '/projects/p1/board?stack=st1')
  })

  it.each([
    ['TO_DO', 'TO_DO'],
    ['WORKING', 'WORKING'],
    ['IN_REVIEW', 'IN_REVIEW'],
    ['DONE', 'IN_REVIEW'],
  ] as const)('reads a %s status that is not in the release as %s', async (statusRole, stage) => {
    serving([aProofIssue({ statusRole })])

    mount()

    await screen.findByTestId('ShipRoom.Stages')
    expect(tile(stage)).toHaveTextContent('PRJ-1')
  })

  it('notes what is blocked and what has no case', async () => {
    serving([aProofIssue({ statusRole: 'WORKING', blocked: true }), aProofIssue({ key: 'PRJ-2' })])

    mount()

    await screen.findByTestId('ShipRoom.Stages')
    expect(tile('WORKING')).toHaveTextContent('1 blocked')
    expect(tile('TO_DO')).toHaveTextContent('1 with no test case')
  })

  it('says so where the release has no story', async () => {
    serving([])

    mount()

    expect(await screen.findByTestId('ShipRoom.Stages.Region.Empty')).toBeInTheDocument()
  })

  it('says the read failed, with a retry', async () => {
    drivingAFailedRead()
    vi.spyOn(api, 'get').mockRejectedValue(new ApiError(500, 'Server Error'))

    mount()

    expect(await screen.findByTestId('ShipRoom.Stages.Region.Retry')).toBeInTheDocument()
  })
})
