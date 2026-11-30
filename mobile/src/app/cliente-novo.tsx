import { useEffect, useState } from 'react'
import { View, Text, TextInput, Pressable, ScrollView } from 'react-native'
import { SafeAreaView } from 'react-native-safe-area-context'
import { useRouter, useLocalSearchParams } from 'expo-router'
import { Ionicons } from '@expo/vector-icons'
import { criarEstilos, radius, space, font, useCores } from '@/ui/theme'
import { db } from '@/db/instance'
import { MENSAGEM_EM_ENVIO, MENSAGEM_JA_ENVIADO, podeAlterar } from '@/sync/emEnvio'
import { avisar } from '@/ui/confirmar'
import { uuid } from '@/lib/uuid'
import { maskCpf, maskPhone } from '@/lib/masks'
import { validateCliente, isValid, type ClienteFormErrors } from '@/features/clientes/validateCliente'
import type { PendingCliente } from '@/db/types'

/** Cadastro rápido de cliente. Também corrige um ainda não enviado (`?editar=<uuid>`). */
export default function ClienteNovo() {
  const styles = useEstilos()
  const cores = useCores()
  const router = useRouter()
  const params = useLocalSearchParams<{ editar?: string }>()
  // Cliente ainda não enviado que está sendo corrigido; mantém o uuid e o endereço.
  const [original, setOriginal] = useState<PendingCliente | null>(null)
  const [nome, setNome] = useState('')
  const [cpf, setCpf] = useState('')
  const [telefone, setTelefone] = useState('')
  const [errors, setErrors] = useState<ClienteFormErrors>({})
  const [saving, setSaving] = useState(false)

  useEffect(() => {
    if (!params.editar) return
    ;(async () => {
      const local = (await db.getPendingClientes()).find((c) => c.uuid === params.editar && c.syncedAt === null)
      // Já foi enviado (ou não existe mais): não há o que corrigir aqui.
      if (!local) {
        router.back()
        return
      }
      setOriginal(local)
      setNome(local.nome)
      setCpf(maskCpf(local.cpf))
      setTelefone(local.telefone ?? '')
      // Abre já apontando o que o servidor vai recusar.
      setErrors(validateCliente({ nome: local.nome, cpf: local.cpf }))
    })()
  }, [params.editar, router])

  async function salvar() {
    const e = validateCliente({ nome, cpf })
    setErrors(e)
    if (!isValid(e)) return
    // MOB-03: não corrige o que está sendo enviado (ou ficou sem resposta).
    if (!(await podeAlterar(db, original?.uuid))) {
      avisar('Envio em andamento', MENSAGEM_EM_ENVIO)
      return
    }
    // Foi enviado enquanto a tela estava aberta: a correção não chegaria ao servidor.
    if (original && !(await db.getPendingClientes()).some((c) => c.uuid === original.uuid && c.syncedAt === null)) {
      avisar('Já enviado', MENSAGEM_JA_ENVIADO)
      return
    }
    setSaving(true)
    try {
      await db.addCliente({
        logradouro: null,
        numero: null,
        bairro: null,
        cidade: null,
        cep: null,
        ...original,
        uuid: original?.uuid ?? uuid(),
        nome: nome.trim(),
        cpf: cpf.trim(),
        telefone: telefone || null,
        syncedAt: null,
      })
      router.back()
    } finally {
      setSaving(false)
    }
  }

  return (
    <SafeAreaView style={styles.safe} edges={['top', 'left', 'right']}>
      <View style={styles.header}>
        <Pressable onPress={() => router.back()} accessibilityLabel="Fechar" style={styles.close}>
          <Ionicons name="close" size={22} color={cores.ink2} />
        </Pressable>
        <Text style={styles.title}>{original ? 'Corrigir cliente' : 'Novo cliente'}</Text>
      </View>

      <ScrollView contentContainerStyle={styles.body}>
        <View style={styles.field}>
          <Text style={styles.label}>Nome *</Text>
          <TextInput value={nome} onChangeText={setNome} placeholder="Nome do cliente" placeholderTextColor={cores.ink4} style={[styles.input, errors.nome && styles.inputErr]} />
          {errors.nome && <Text style={styles.err}>{errors.nome}</Text>}
        </View>

        <View style={styles.field}>
          <Text style={styles.label}>CPF *</Text>
          <TextInput value={cpf} onChangeText={(v) => setCpf(maskCpf(v))} keyboardType="number-pad" placeholder="000.000.000-00" placeholderTextColor={cores.ink4} style={[styles.input, errors.cpf && styles.inputErr]} />
          {errors.cpf && <Text style={styles.err}>{errors.cpf}</Text>}
        </View>

        <View style={styles.field}>
          <Text style={styles.label}>Telefone</Text>
          <TextInput value={telefone} onChangeText={(v) => setTelefone(maskPhone(v))} keyboardType="phone-pad" placeholder="(00) 00000-0000" placeholderTextColor={cores.ink4} style={styles.input} />
        </View>
      </ScrollView>

      <View style={styles.footer}>
        <Pressable onPress={salvar} disabled={saving} style={({ pressed }) => [styles.save, (saving || pressed) && { opacity: 0.7 }]}>
          <Text style={styles.saveText}>{saving ? 'Salvando…' : 'Salvar cliente'}</Text>
        </Pressable>
      </View>
    </SafeAreaView>
  )
}

const useEstilos = criarEstilos((cores) => ({
  safe: { flex: 1, backgroundColor: cores.bg },
  header: { flexDirection: 'row', alignItems: 'center', gap: space(3), paddingHorizontal: space(4), paddingVertical: space(3.5), borderBottomWidth: 1, borderBottomColor: cores.line2, backgroundColor: cores.surface },
  close: { width: 38, height: 38, borderRadius: 11, alignItems: 'center', justifyContent: 'center' },
  title: { fontSize: 17, fontFamily: font.semibold, color: cores.ink },

  body: { padding: space(4), gap: space(4) },
  field: { gap: space(1.5) },
  label: { fontSize: 12.5, fontFamily: font.semibold, color: cores.ink2 },
  input: { fontFamily: font.regular, borderWidth: 1, borderColor: cores.line, backgroundColor: cores.surface, borderRadius: radius.sm, paddingHorizontal: space(3), paddingVertical: space(3), fontSize: 15, color: cores.ink },
  inputErr: { borderColor: cores.bad },
  err: { fontFamily: font.regular, fontSize: 12, color: cores.bad },

  footer: { padding: space(4), borderTopWidth: 1, borderTopColor: cores.line, backgroundColor: cores.surface },
  save: { backgroundColor: cores.brand, borderRadius: radius.sm, paddingVertical: space(3.75), alignItems: 'center' },
  saveText: { color: cores.onBrand, fontSize: 15, fontFamily: font.semibold },
}))
