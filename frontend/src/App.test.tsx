import { render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from './App'

describe('App', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('backend sağlıklıysa "Çalışıyor" gösterir', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: true }))
    render(<App />)
    expect(await screen.findByText('Çalışıyor')).toBeInTheDocument()
  })

  it('backend erişilemezse "Ulaşılamıyor" gösterir', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new Error('network')))
    render(<App />)
    expect(await screen.findByText('Ulaşılamıyor')).toBeInTheDocument()
  })
})
