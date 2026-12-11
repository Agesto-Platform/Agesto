import { describe, it, expect, vi, beforeEach } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { AppShell } from './AppShell'

// O casco sem rede: o que busca dados (Agente, sino, assinatura, conta) sai do caminho.
vi.mock('./AgentPanel', () => ({ AgentPanel: () => null }))
vi.mock('./AvisosSino', () => ({ AvisosSino: () => null }))
vi.mock('../features/assinatura/AvisoAssinatura', () => ({ AvisoAssinatura: () => null }))
vi.mock('../components/Mascote', () => ({ Mascote: () => null }))
vi.mock('../auth/useAuth', () => ({ useAuth: () => ({ user: null, logout: vi.fn() }) }))
vi.mock('../features/parametrizacao/queries', () => ({ useConfiguracao: () => ({ data: undefined }) }))
vi.mock('./useConta', () => ({
  useConta: () => ({ nome: 'Davi', email: 'davi@exemplo.com', inicial: 'D', empresa: null }),
  saudacao: () => 'Boa tarde',
}))

/** jsdom não tem matchMedia: responde às consultas de largura do casco para a janela dada. */
function janela(largura: number) {
  window.matchMedia = ((query: string) => {
    const max = /max-width:\s*(\d+)px/.exec(query)
    const min = /min-width:\s*(\d+)px/.exec(query)
    const matches = max ? largura <= Number(max[1]) : min ? largura >= Number(min[1]) : false
    return {
      matches,
      media: query,
      onchange: null,
      addEventListener: () => {},
      removeEventListener: () => {},
      addListener: () => {},
      removeListener: () => {},
      dispatchEvent: () => false,
    }
  }) as typeof window.matchMedia
}

function renderizar() {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(
    <QueryClientProvider client={qc}>
      <MemoryRouter initialEntries={['/']}>
        <Routes>
          <Route element={<AppShell />}>
            <Route path="/" element={<p>Conteúdo da tela</p>} />
          </Route>
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

// UX-06: atalho para o conteúdo, landmark <main> e menu fechado fora do Tab no celular.
describe('AppShell', () => {
  beforeEach(() => {
    localStorage.clear()
  })

  it('tem um <main id="conteudo"> com a tela dentro', () => {
    janela(1280)
    renderizar()
    const main = screen.getByRole('main')
    expect(main).toHaveAttribute('id', 'conteudo')
    expect(main).toHaveTextContent('Conteúdo da tela')
  })

  it('o primeiro Tab cai em "Pular para o conteúdo", que leva o foco ao <main>', async () => {
    janela(1280)
    renderizar()
    const user = userEvent.setup()

    await user.tab()
    const pular = screen.getByRole('link', { name: 'Pular para o conteúdo' })
    expect(pular).toHaveFocus()

    await user.keyboard('{Enter}')
    expect(screen.getByRole('main')).toHaveFocus()
  })

  it('no desktop a sidebar nunca fica inert', () => {
    janela(1280)
    renderizar()
    expect(screen.getByRole('complementary', { name: 'Navegação' })).not.toHaveAttribute('inert')
  })

  it('no celular, o menu fechado fica inert e sai do inert ao abrir', async () => {
    janela(375)
    renderizar()
    const user = userEvent.setup()
    const sidebar = screen.getByRole('complementary', { name: 'Navegação' })

    expect(sidebar).toHaveAttribute('inert')
    await user.click(screen.getByRole('button', { name: 'Abrir menu' }))
    expect(sidebar).not.toHaveAttribute('inert')
  })
})
