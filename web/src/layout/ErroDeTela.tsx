import { Component, type ReactNode } from 'react'
import { useLocation } from 'react-router-dom'
import { Button, Empty } from '../components/ui'
import { falhaAoCarregarTela } from '../lib/novaVersao'

type Props = {
  children: ReactNode
  /** Quando muda (outra rota), a barreira tenta mostrar a tela de novo. */
  chave?: string
  recarregar?: () => void
}
type State = { temErro: boolean; erro: unknown; chave?: string }

/**
 * Barreira de erro: se uma tela quebrar ao abrir ou ao desenhar, mostra uma
 * mensagem com "Recarregar" no lugar dela, em vez de deixar o painel em branco.
 * O resto (menu, topo e o aviso de nova versão) continua na tela.
 */
export class BarreiraDeErro extends Component<Props, State> {
  state: State = { temErro: false, erro: null, chave: this.props.chave }

  static getDerivedStateFromError(erro: unknown): Partial<State> {
    return { temErro: true, erro }
  }

  static getDerivedStateFromProps(props: Props, state: State): Partial<State> | null {
    if (props.chave !== state.chave) return { temErro: false, erro: null, chave: props.chave }
    return null
  }

  render() {
    if (!this.state.temErro) return this.props.children
    const versaoNova = falhaAoCarregarTela(this.state.erro)
    const recarregar = this.props.recarregar ?? (() => window.location.reload())
    return (
      <div className="erro-tela" role="alert">
        <Empty icon="alert" title={versaoNova ? 'Não foi possível abrir esta tela.' : 'Algo deu errado nesta tela.'}>
          {versaoNova
            ? 'Pode ser a internet ou uma versão nova do Agesto. Recarregue para continuar.'
            : 'Recarregue a página. Se o erro continuar, fale com o suporte.'}
        </Empty>
        <Button variant="primary" onClick={recarregar}>
          Recarregar
        </Button>
      </div>
    )
  }
}

/** A barreira presa à rota: ao ir para outra tela, o erro da anterior some. */
export function BarreiraDaRota({ children }: { children: ReactNode }) {
  const { pathname } = useLocation()
  return <BarreiraDeErro chave={pathname}>{children}</BarreiraDeErro>
}
