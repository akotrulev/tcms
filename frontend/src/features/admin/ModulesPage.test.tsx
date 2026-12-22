import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { CompanyModules, PermissionKey } from '../../api/types'
import { TestProviders } from '../../test/TestProviders'
import { allModules, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { ModuleOffPage } from '../modules/ModuleOffPage'
import { ModulesPage } from './ModulesPage'

function serve(modules: CompanyModules, keys: PermissionKey[] = ['company:settings']) {
  vi.spyOn(api, 'get').mockImplementation((async () => ({
    ...heldPermissions(keys, {}, null),
    modules,
  })) as typeof api.get)
}

function show(page = <ModulesPage />) {
  render(<TestProviders client={createTestQueryClient()}>{page}</TestProviders>)
}

describe('ModulesPage', () => {
  it('disables the switches and says it is saving while a change is on its way', async () => {
    serve(allModules({ time: false, billing: false }))
    const put = vi.spyOn(api, 'put').mockImplementation(() => new Promise(() => {}))
    show()

    await userEvent.setup().click(await screen.findByRole('switch', { name: 'Time' }))

    expect(screen.getByRole('switch', { name: 'Time' })).toBeChecked()
    expect(screen.getByRole('switch', { name: 'Staffing' })).toBeDisabled()
    expect(screen.getByRole('status')).toHaveTextContent('Saving…')
    expect(put).toHaveBeenCalledWith('/company/modules', allModules({ billing: false }))
  })

  it('names Billing in the confirmation when it goes with Clients', async () => {
    serve(allModules())
    show()

    await userEvent.setup().click(await screen.findByRole('switch', { name: 'Clients' }))

    expect(screen.getByRole('dialog')).toHaveTextContent('Billing needs Clients, so it is switched off too.')
    expect(screen.getByRole('button', { name: 'Switch Clients and Billing off' })).toBeEnabled()
  })

  it('puts focus back on the switch when the confirmation is cancelled', async () => {
    serve(allModules())
    const user = userEvent.setup()
    show()

    await user.click(await screen.findByRole('switch', { name: 'Staffing' }))
    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.getByRole('switch', { name: 'Staffing' })).toHaveFocus())
  })

  it('offers no switch to somebody without company settings', async () => {
    serve(allModules(), ['company:read'])
    show()

    await waitFor(() => expect(screen.getByTestId('Modules.Denied')).toHaveTextContent('company:settings'))
    expect(screen.queryByRole('switch')).not.toBeInTheDocument()
  })
})

describe('ModuleOffPage', () => {
  it('offers a company administrator the way to the switches', async () => {
    serve(allModules({ billing: false }))
    show(<ModuleOffPage module="billing" />)

    expect(await screen.findByRole('link', { name: 'Manage modules' })).toHaveAttribute('href', '/admin/modules')
    expect(screen.getByRole('heading', { name: 'Billing is switched off' })).toBeInTheDocument()
  })
})
