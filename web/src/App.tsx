import { useEffect, useState } from 'react'
import { type Account, getAccount, isSignUpOpen, signOut } from './account/account'
import AccountForm from './account/AccountForm'

type Session =
  | { status: 'loading' }
  | { status: 'unavailable' }
  | { status: 'signed-out'; signUpOpen: boolean }
  | { status: 'signed-in'; account: Account }

async function loadSession(): Promise<Session> {
  try {
    const account = await getAccount()
    return account
      ? { status: 'signed-in', account }
      : { status: 'signed-out', signUpOpen: await isSignUpOpen() }
  } catch {
    return { status: 'unavailable' }
  }
}

function App() {
  const [session, setSession] = useState<Session>({ status: 'loading' })

  useEffect(() => {
    let ignore = false
    void loadSession().then((loaded) => {
      if (!ignore) {
        setSession(loaded)
      }
    })
    return () => {
      ignore = true
    }
  }, [])

  async function reload() {
    setSession({ status: 'loading' })
    setSession(await loadSession())
  }

  return (
    <main>
      <h1>Vire</h1>
      {session.status === 'loading' && <p role="status">Loading…</p>}
      {session.status === 'unavailable' && (
        <>
          <p role="alert">Can't reach Vire right now.</p>
          <button type="button" onClick={reload}>
            Try again
          </button>
        </>
      )}
      {session.status === 'signed-out' && (
        <>
          <p>Understand your money, save more and decide with peace of mind.</p>
          <AccountForm
            signUpOpen={session.signUpOpen}
            onSignedIn={(account) => setSession({ status: 'signed-in', account })}
          />
        </>
      )}
      {session.status === 'signed-in' && <Home account={session.account} onSignedOut={reload} />}
    </main>
  )
}

function Home({ account, onSignedOut }: { account: Account; onSignedOut: () => void }) {
  const [failed, setFailed] = useState(false)

  async function handleSignOut() {
    setFailed(false)
    try {
      await signOut()
      onSignedOut()
    } catch {
      setFailed(true)
    }
  }

  return (
    <>
      <p>
        Signed in as <strong>{account.email}</strong>
      </p>
      <button type="button" onClick={handleSignOut}>
        Sign out
      </button>
      {failed && (
        <p role="alert" className="error">
          You're still signed in. Check your connection and try again.
        </p>
      )}
    </>
  )
}

export default App
