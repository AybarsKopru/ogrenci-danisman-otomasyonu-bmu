import { MAILPIT_URL } from './env'

interface MailpitSearch {
  messages: { ID: string; Created: string }[]
}

interface MailpitMessage {
  Text: string
}

/**
 * Sistemin gönderdiği e-postayı Mailpit'ten (sahte e-posta sunucusu) okur ve içindeki bağlantıyı döner.
 * E-postalar kuyruktan birkaç saniye içinde gönderildiği için belirli bir süre boyunca tekrar bakılır.
 */
export async function waitForEmailLink(to: string, pathPart: string, timeoutMs = 45_000): Promise<string> {
  const deadline = Date.now() + timeoutMs
  while (Date.now() < deadline) {
    const search = (await (await fetch(`${MAILPIT_URL}/api/v1/search?query=${encodeURIComponent(`to:${to}`)}`)).json()) as MailpitSearch
    for (const summary of search.messages ?? []) {
      const message = (await (await fetch(`${MAILPIT_URL}/api/v1/message/${summary.ID}`)).json()) as MailpitMessage
      const link = message.Text.match(/https?:\/\/\S+/g)?.find((url) => url.includes(pathPart))
      if (link) return link
    }
    await new Promise((resolve) => setTimeout(resolve, 1_500))
  }
  throw new Error(`${to} adresine "${pathPart}" bağlantılı e-posta ${timeoutMs / 1000} sn içinde gelmedi.`)
}
