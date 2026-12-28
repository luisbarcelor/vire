const features = [
  { title: 'Quick to fill in', text: "Add expenses and income in seconds, or just the month's total." },
  { title: 'Your month at a glance', text: "See what comes in, what goes out and what's left." },
  { title: 'Short lessons', text: 'Learn a little at a time, with a weekly tip based on your own numbers.' },
  { title: 'A daily summary', text: 'Only if you want one, at the time you choose.' },
  { title: 'Simple from the start', text: 'Begin with an easy setup and show only what you need.' },
  { title: 'Your data, with you', text: 'Add expenses offline and download everything in Excel.' },
]

function Landing({ signUpClosed }: { signUpClosed: boolean }) {
  return (
    <main className="landing">
      <section>
        <p className="badge">Work in progress</p>
        <h1>Understand your money, save more and decide with peace of mind.</h1>
        <p className="lead">
          Vire is a personal finance app for people and families, designed for your phone first. It's still being
          built.{signUpClosed && " Accounts aren't open yet."}
        </p>
      </section>

      <section className="coming card">
        <h2>What's coming first</h2>
        <ul>
          {features.map(({ title, text }) => (
            <li key={title}>
              <h3>{title}</h3>
              <p>{text}</p>
            </li>
          ))}
        </ul>
      </section>
    </main>
  )
}

export default Landing
