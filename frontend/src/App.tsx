import { useEffect, useState } from 'react'

type ApiStatus = 'checking' | 'up' | 'down'

const statusText: Record<ApiStatus, string> = {
  checking: 'Kontrol ediliyor…',
  up: 'Çalışıyor',
  down: 'Ulaşılamıyor',
}

function App() {
  const [status, setStatus] = useState<ApiStatus>('checking')

  useEffect(() => {
    fetch('/api/health')
      .then((res) => setStatus(res.ok ? 'up' : 'down'))
      .catch(() => setStatus('down'))
  }, [])

  return (
    <main>
      <h1>Öğrenci Danışman Otomasyonu</h1>
      <p>
        Backend durumu: <strong>{statusText[status]}</strong>
      </p>
    </main>
  )
}

export default App
