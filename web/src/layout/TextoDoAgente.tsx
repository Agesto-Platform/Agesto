import { Fragment, type ReactNode } from 'react'

/**
 * Resposta do Agente com a formatação que o prompt permite: negrito (**assim**), listas
 * ("- " ou "1. ") e parágrafos. Vira elementos do React, nunca HTML; o que vier fora disso
 * (tabela, link) aparece como texto.
 */
type Bloco = { tipo: 'p'; linhas: string[] } | { tipo: 'ul' | 'ol'; itens: string[] }

const MARCADOR = /^\s*[-*•]\s+(.*)$/
const NUMERO = /^\s*\d{1,2}[.)]\s+(.*)$/
const TITULO = /^\s*#{1,6}\s+(.*?)[\s#]*$/
// Negrito: começa e termina em letra, sem asterisco no meio.
const NEGRITO = /\*\*([^\s*](?:[^*]*[^\s*])?)\*\*/g

function blocos(texto: string): Bloco[] {
  const saida: Bloco[] = []
  let atual: Bloco | null = null
  const item = (tipo: 'ul' | 'ol', t: string) => {
    if (atual?.tipo === tipo) atual.itens.push(t)
    else saida.push((atual = { tipo, itens: [t] }))
  }
  for (const linha of texto.split(/\r?\n/)) {
    const titulo = TITULO.exec(linha)
    const marcador = MARCADOR.exec(linha)
    const numero = NUMERO.exec(linha)
    if (!linha.trim()) atual = null
    else if (titulo) {
      // O painel não tem títulos: vira uma linha em negrito.
      saida.push({ tipo: 'p', linhas: [`**${titulo[1].replace(/\*\*/g, '')}**`] })
      atual = null
    } else if (marcador) item('ul', marcador[1])
    else if (numero) item('ol', numero[1])
    else if (atual?.tipo === 'p') atual.linhas.push(linha.trim())
    else saida.push((atual = { tipo: 'p', linhas: [linha.trim()] }))
  }
  return saida
}

const semCrases = (t: string) => t.replace(/`([^`]+)`/g, '$1')

function emLinha(texto: string): ReactNode[] {
  // split com um grupo: posições ímpares são o que estava entre os asteriscos
  return texto.split(NEGRITO).map((parte, i) => (i % 2 === 1 ? <strong key={i}>{semCrases(parte)}</strong> : semCrases(parte)))
}

export function TextoDoAgente({ texto }: { texto: string }) {
  return (
    <div className="msg-texto">
      {blocos(texto).map((b, i) => {
        if (b.tipo === 'p')
          return (
            <p key={i}>
              {b.linhas.map((l, j) => (
                <Fragment key={j}>
                  {j > 0 && <br />}
                  {emLinha(l)}
                </Fragment>
              ))}
            </p>
          )
        const itens = b.itens.map((t, j) => <li key={j}>{emLinha(t)}</li>)
        return b.tipo === 'ul' ? <ul key={i}>{itens}</ul> : <ol key={i}>{itens}</ol>
      })}
    </div>
  )
}
