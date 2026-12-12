# C4 model

The [C4 model](https://c4model.com) shows the architecture as maps at different zoom levels: the system in
its surroundings, then its runnable parts, then the parts inside each. These diagrams are the single source;
[arc42](../02-arc42/README.md) links here instead of copying them.

| Level | Diagram | Shows | Audience |
|-------|---------|-------|----------|
| 1 | [System Context](01-system-context.md) | The ledger as one box and the people who use it | Everyone |
| 2 | [Container](02-container.md) | Web UI, Ledger API, Ledger Database, Catalog Cache | Technical people |
| 3 | [Component](03-component.md) | The parts inside the Ledger API and the Web UI | Developers |
| 4 | [Code](04-code.md) | The ledger's data model | Developers |
| + | [Deployment](05-deployment.md) | Where the containers run: Render and Neon, or Docker Compose locally | Developers, operators |

## Legend

```mermaid
flowchart LR
    p(["<b>Person</b>"])
    s["<b>Software system</b><br/>this one"]
    c["<b>Container</b>"]
    k["<b>Component</b>"]
    x["<b>External system</b>"]
    d[("<b>Data store</b>")]
    classDef c4person fill:#08427b,stroke:#052e56,color:#ffffff
    classDef c4system fill:#1168bd,stroke:#0b4884,color:#ffffff
    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    classDef c4component fill:#85bbf0,stroke:#5d82a8,color:#000000
    classDef c4external fill:#999999,stroke:#6b6b6b,color:#ffffff
    class p c4person
    class s c4system
    class c,d c4container
    class k c4component
    class x c4external
```

## Notation rules

1. Every element shows its name, its type in brackets, its technology and one line of responsibility.
2. Every arrow points one way and says what it does and over what protocol.
3. Every diagram's heading names its level and scope.
4. At most about 15–20 elements per diagram.
5. The same names everywhere: in every level, in arc42, in the ADRs and in the RTM.
6. Only what exists: every element and arrow is backed by code or configuration.
