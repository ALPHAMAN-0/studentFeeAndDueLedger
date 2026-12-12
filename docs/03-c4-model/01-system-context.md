# C4 Level 1: System Context, Student Fee & Due Ledger

The ledger and the people who use it. It calls no outside system at run time: there is no login provider,
payment gateway, SMS or email.

```mermaid
flowchart TB
    cashier(["<b>Cashier</b><br/>[Person]<br/>Admits students, takes and reverses payments, reads the branch reports"])
    admin(["<b>Institute Admin</b><br/>[Person]<br/>Adds branches and programs, changes course fees"])
    ledger["<b>Student Fee & Due Ledger</b><br/>[Software System]<br/>Keeps each student's fee, payments, reversals and due, per branch"]

    cashier -->|"Records admissions and payments using<br/>[HTTPS, web browser]"| ledger
    admin -->|"Manages the catalog using<br/>[HTTPS, web browser]"| ledger

    classDef c4person fill:#08427b,stroke:#052e56,color:#ffffff
    classDef c4system fill:#1168bd,stroke:#0b4884,color:#ffffff
    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    classDef c4component fill:#85bbf0,stroke:#5d82a8,color:#000000
    classDef c4external fill:#999999,stroke:#6b6b6b,color:#ffffff
    class cashier,admin c4person
    class ledger c4system
```

## Elements

| Element | Type | Technology | Responsibility |
|---------|------|------------|----------------|
| Cashier | Person | Web browser | Works at one branch (chosen in a dropdown): admits students, takes payments, reverses wrong ones, reads the daily collection and due report |
| Institute Admin | Person (inferred role) | Web browser | Uses the Setup page: branches, programs with courses, fee changes. The app has no login, so this is a role, not an account |
| Student Fee & Due Ledger | Software System | .NET 10, React 19, PostgreSQL 17, Redis 7 | Records the money and computes every due, receipt and report |

## Relationships

| From | To | Description | Protocol / technology |
|------|----|-------------|-----------------------|
| Cashier | Student Fee & Due Ledger | Admits students, takes and reverses payments, reads reports | HTTPS in a web browser |
| Institute Admin | Student Fee & Due Ledger | Creates branches and programs, changes fees | HTTPS in a web browser |

**Evidence:** `frontend/src/App.tsx`, `frontend/src/pages/`, `docs/api.md`
