import { useEffect, useState, useSyncExternalStore } from 'react'
import { type Account, getAccount, isSignUpOpen, signOut } from './account/account'
import AccountForm from './account/AccountForm'
import ForgotPassword from './account/ForgotPassword'
import ResetPassword from './account/ResetPassword'
import Landing from './Landing'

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

function subscribeToHash(onChange: () => void) {
  window.addEventListener('hashchange', onChange)
  return () => window.removeEventListener('hashchange', onChange)
}

function App() {
  const hash = useSyncExternalStore(subscribeToHash, () => window.location.hash)
  const page = hash.split('?')[0]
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
    <>
      <header>
        <a href="#" className="wordmark">
          <img src="/favicon.svg" alt="" />
          <span>Vire</span>
        </a>
        {(session.status === 'signed-out' || session.status === 'unavailable') && (
          <HeaderLink page={page} />
        )}
      </header>
      <Screen session={session} hash={hash} setSession={setSession} reload={reload} />
      <footer>
        <p>
          Built by <a href="https://github.com/luisbarcelor">Luis Barceló</a>
        </p>
        <a href="https://github.com/luisbarcelor/vire">Source code on GitHub</a>
      </footer>
    </>
  )
}

function HeaderLink({ page }: { page: string }) {
  const isAccountPage = ['#sign-in', '#forgot-password', '#reset-password'].includes(page)

  if (!isAccountPage) {
    return (
      <a href="#sign-in" className="button">
        Sign in
      </a>
    )
  }

  return (
    <a href={page === '#forgot-password' ? '#sign-in' : '#'} className="button">
      Back
    </a>
  )
}

type ScreenProps = {
  session: Session
  hash: string
  setSession: (session: Session) => void
  reload: () => void
}

function Screen({ session, hash, setSession, reload }: ScreenProps) {
  const [page, values = ''] = hash.split('?')

  // Before looking at the session, because an emailed link must also work while signed in.
  if (page === '#reset-password') {
    return (
      <main className="narrow">
        <div className="card">
          {/* The key gives each link a fresh form. */}
          <ResetPassword key={hash} linkValues={values} onReset={reload} />
        </div>
      </main>
    )
  }

  if (session.status === 'loading') {
    return (
      <main className="narrow">
        <p role="status">Loading…</p>
      </main>
    )
  }

  if (session.status === 'signed-in') {
    return (
      <main className="narrow">
        <Home account={session.account} onSignedOut={reload} />
      </main>
    )
  }

  if (page !== '#sign-in' && page !== '#forgot-password') {
    return <Landing signUpClosed={session.status === 'signed-out' && !session.signUpOpen} />
  }

  return (
    <main className="narrow">
      {session.status === 'unavailable' ? (
        <div className="card">
          <p role="alert">Can't reach Vire right now.</p>
          <button type="button" onClick={reload}>
            Try again
          </button>
        </div>
      ) : (
        <div className="card">
          {page === '#forgot-password' ? (
            <ForgotPassword />
          ) : (
            <AccountForm
              signUpOpen={session.signUpOpen}
              onSignedIn={(account) => setSession({ status: 'signed-in', account })}
            />
          )}
        </div>
      )}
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
    <div className="card">
      <h1>Welcome to Vire</h1>
      <p>
        Signed in as <strong>{account.email}</strong>
      </p>
      <p className="muted">There's nothing to do here yet. The money features are still being built.</p>
      <button type="button" onClick={handleSignOut}>
        Sign out
      </button>
      {failed && (
        <p role="alert" className="error">
          You're still signed in. Check your connection and try again.
        </p>
      )}
    </div>
  )
}

export default App
