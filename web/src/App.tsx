import { useEffect, useState, useSyncExternalStore } from 'react'
import { type Account, getAccount, isSignUpOpen, signOut } from './account/account'
import FinishSignUp from './account/FinishSignUp'
import ForgotPassword from './account/ForgotPassword'
import { clearPendingEmail } from './account/pendingSignUp'
import ResetPassword from './account/ResetPassword'
import SignIn from './account/SignIn'
import SignUp from './account/SignUp'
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
        // An emailed link can create an account and sign in before a slow first check ends.
        setSession((current) => (current.status === 'loading' ? loaded : current))
      }
    })
    return () => {
      ignore = true
    }
  }, [])

  useEffect(() => {
    if (session.status === 'signed-in') {
      clearPendingEmail()
    }
  }, [session.status])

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
  const backTo: Record<string, string> = {
    '#sign-in': '#',
    '#sign-up': '#sign-in',
    '#finish-sign-up': '#',
    '#forgot-password': '#sign-in',
    '#reset-password': '#',
  }

  if (!(page in backTo)) {
    return (
      <a href="#sign-in" className="button">
        Sign in
      </a>
    )
  }

  return (
    <a href={backTo[page]} className="button">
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

  function handleCreated(account: Account) {
    // Leaves the form, and "back" must not return to a used link.
    window.location.replace('#')
    setSession({ status: 'signed-in', account })
  }

  // Emailed links come before looking at the session, because they must also work while signed in.
  if (page === '#finish-sign-up') {
    return (
      <main className="narrow">
        <div className="card">
          <FinishSignUp key={hash} linkValues={values} onCreated={handleCreated} />
        </div>
      </main>
    )
  }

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

  if (page !== '#sign-in' && page !== '#sign-up' && page !== '#forgot-password') {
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
            <ForgotPassword key={hash} startingEmail={new URLSearchParams(values).get('email') ?? ''} />
          ) : page === '#sign-up' && session.signUpOpen ? (
            <SignUp />
          ) : (
            <SignIn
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
