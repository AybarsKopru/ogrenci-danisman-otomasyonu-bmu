import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { json } from '../../test/mockApi'
import { importDto, page } from '../../test/fixtures'
import { renderApp, testUsers } from '../../test/renderApp'

const rows = page([
  { rowNumber: 1, studentNumber: '2026001', fullName: 'Deniz Ak', action: 'Create', outcome: 'NotApplied', messages: [], studentId: null },
  { rowNumber: 2, studentNumber: '2026002', fullName: 'Ece Su', action: 'Invalid', outcome: 'NotApplied', messages: ['TC kimlik no geçersiz.'], studentId: null },
])

describe('okul sisteminden aktarım', () => {
  it('önizleme hazırlanırken durumu yoklar; hazır olunca satırları ve onay düğmesini gösterir', async () => {
    let calls = 0
    renderApp('/aktarimlar/60000000-0000-0000-0000-000000000001', {
      user: testUsers.official,
      handlers: {
        'GET /api/v1/imports/:id': () => {
          calls += 1
          return json(200, importDto(calls === 1 ? { status: 'Pending', totalRows: 0 } : {}))
        },
        'GET /api/v1/imports/:id/rows': json(200, rows),
      },
    })

    expect(await screen.findByText(/Okul sisteminden veriler alınıyor/)).toBeInTheDocument()
    expect(await screen.findByRole('button', { name: 'Onayla ve uygula' }, { timeout: 4000 })).toBeInTheDocument()
    const table = await screen.findByRole('table', { name: 'Aktarım satırları' })
    expect(within(table).getByText('TC kimlik no geçersiz.')).toBeInTheDocument()
  })

  it('onaylarken son okunan sürümü gönderir', async () => {
    const { userEvent, api } = renderApp('/aktarimlar/60000000-0000-0000-0000-000000000001', {
      user: testUsers.official,
      handlers: {
        'GET /api/v1/imports/:id': json(200, importDto()),
        'GET /api/v1/imports/:id/rows': json(200, rows),
        'POST /api/v1/imports/:id/commit': json(202, importDto({ status: 'Committing' })),
      },
    })

    await userEvent.click(await screen.findByRole('button', { name: 'Onayla ve uygula' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByText(/12 yeni öğrenci eklenecek ve 5 kayıt güncellenecek/)).toBeInTheDocument()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Onayla ve uygula' }))

    await waitFor(() => expect(api.callsTo('POST', '/api/v1/imports/60000000-0000-0000-0000-000000000001/commit')[0]?.body).toEqual({ version: 3 }))
  })

  it('sayı kutucuğuna tıklanınca satırlar o işleme göre filtrelenir', async () => {
    const { userEvent, api } = renderApp('/aktarimlar/60000000-0000-0000-0000-000000000001', {
      user: testUsers.official,
      handlers: {
        'GET /api/v1/imports/:id': json(200, importDto()),
        'GET /api/v1/imports/:id/rows': json(200, rows),
      },
    })

    await userEvent.click(await screen.findByRole('button', { name: /Hatalı/ }))

    await waitFor(() =>
      expect(api.callsTo('GET', '/api/v1/imports/60000000-0000-0000-0000-000000000001/rows').at(-1)?.query.get('action')).toBe('Invalid'),
    )
  })
})
