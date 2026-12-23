import { useState } from 'react'
import { View, Text, Pressable, ActivityIndicator, Linking } from 'react-native'
import { Ionicons } from '@expo/vector-icons'
import { Screen } from '@/ui/Screen'
import { criarEstilos, radius, space, font, useCores } from '@/ui/theme'
import { useAuth } from '@/auth/useAuth'
import { useSairComAviso } from '@/auth/useSairComAviso'
import { ApiError } from '@/lib/errors'

/** Aceite dos termos de uso e da política de privacidade (B6), antes de usar o app. */
export default function AceitarTermos() {
  const styles = useEstilos()
  const cores = useCores()
  const { termos, aceitarTermos } = useAuth()
  const sair = useSairComAviso()
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function onAceitar() {
    setError(null)
    setBusy(true)
    try {
      // A guarda de rota segue para a próxima etapa quando a pendência some.
      await aceitarTermos()
    } catch (e) {
      setError(e instanceof ApiError ? e.message : 'Não foi possível registrar o aceite. Verifique a conexão.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <Screen>
      <View style={styles.wrap}>
        <Text style={styles.title}>Termos de uso e privacidade</Text>
        <Text style={styles.sub}>
          Para usar o Agesto, leia os termos de uso e a política de privacidade. Eles dizem como o app funciona e como
          tratamos os seus dados e os dos clientes.
        </Text>

        <Documento titulo="Termos de uso" url={termos?.urlTermos ?? null} />
        <Documento titulo="Política de privacidade" url={termos?.urlPrivacidade ?? null} />
        {termos && <Text style={styles.versao}>Versão {termos.versao}</Text>}

        {error && <Text style={styles.error}>{error}</Text>}

        <Pressable
          onPress={onAceitar}
          disabled={busy}
          accessibilityRole="button"
          style={({ pressed }) => [styles.button, (pressed || busy) && { opacity: 0.85 }]}
        >
          {busy ? <ActivityIndicator color={cores.onBrand} /> : <Text style={styles.buttonText}>Li e aceito</Text>}
        </Pressable>

        <Pressable onPress={sair} disabled={busy} style={styles.sair}>
          <Text style={styles.sairText}>Sair</Text>
        </Pressable>
      </View>
    </Screen>
  )
}

function Documento({ titulo, url }: { titulo: string; url: string | null }) {
  const styles = useEstilos()
  const cores = useCores()
  return (
    <Pressable
      onPress={url ? () => Linking.openURL(url) : undefined}
      disabled={!url}
      accessibilityRole={url ? 'link' : undefined}
      style={({ pressed }) => [styles.doc, pressed && { opacity: 0.8 }]}
    >
      <Ionicons name="document-text-outline" size={20} color={cores.brandInk} />
      <Text style={styles.docText}>{titulo}</Text>
      {url && <Ionicons name="open-outline" size={16} color={cores.ink3} />}
    </Pressable>
  )
}

const useEstilos = criarEstilos((cores) => ({
  wrap: { flex: 1, padding: space(6), gap: space(4), justifyContent: 'center' },
  title: { fontSize: 19, fontFamily: font.semibold, color: cores.ink },
  sub: { fontFamily: font.regular, fontSize: 13.5, color: cores.ink3, marginTop: -space(2) },
  doc: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: space(3),
    borderWidth: 1,
    borderColor: cores.line,
    backgroundColor: cores.surface,
    borderRadius: radius.sm,
    padding: space(3.5),
  },
  docText: { flex: 1, fontSize: 15, fontFamily: font.semibold, color: cores.ink },
  versao: { fontFamily: font.regular, fontSize: 12, color: cores.ink3, marginTop: -space(2) },
  error: { color: cores.bad, fontSize: 13, fontFamily: font.medium },
  button: {
    backgroundColor: cores.brand,
    borderRadius: radius.sm,
    paddingVertical: space(3.5),
    alignItems: 'center',
    marginTop: space(1),
  },
  buttonText: { color: cores.onBrand, fontFamily: font.semibold, fontSize: 15 },
  sair: { alignItems: 'center', paddingVertical: space(2) },
  sairText: { color: cores.ink3, fontFamily: font.semibold, fontSize: 13.5 },
}))
