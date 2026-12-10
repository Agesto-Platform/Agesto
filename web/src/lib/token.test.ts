import { afterEach, describe, expect, it } from 'vitest'
import { clearToken, getDeveTrocarSenha, getToken, setDeveTrocarSenha, setToken } from './token'

afterEach(() => {
  localStorage.clear()
  sessionStorage.clear()
})

// UX-11: "Manter conectado" decide se a sessão sobrevive ao fechar o navegador.
describe('token: manter conectado', () => {
  it('com a marca, guarda no localStorage', () => {
    setToken('t1', true)
    expect(localStorage.getItem('agesto_token')).toBe('t1')
    expect(sessionStorage.getItem('agesto_token')).toBeNull()
    expect(getToken()).toBe('t1')
  })

  it('sem a marca, guarda só na aba (sessionStorage), junto da pendência de senha', () => {
    setToken('t2', false)
    setDeveTrocarSenha(true)
    expect(sessionStorage.getItem('agesto_token')).toBe('t2')
    expect(localStorage.getItem('agesto_token')).toBeNull()
    expect(sessionStorage.getItem('agesto_deve_trocar_senha')).toBe('1')
    expect(getDeveTrocarSenha()).toBe(true)
  })

  it('token novo da mesma sessão fica onde estava', () => {
    setToken('velho', false)
    setToken('novo')
    expect(sessionStorage.getItem('agesto_token')).toBe('novo')
    expect(localStorage.getItem('agesto_token')).toBeNull()
  })

  it('sair limpa os dois lugares', () => {
    localStorage.setItem('agesto_token', 'a')
    sessionStorage.setItem('agesto_token', 'b')
    clearToken()
    expect(getToken()).toBeNull()
  })
})
