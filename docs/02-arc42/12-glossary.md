# 12. Glossary

Domain terms and acronyms used in the code and these docs.

| Term | Definition |
|------|------------|
| ADR | Architecture Decision Record: one file per significant decision, in `docs/04-adr/` |
| Admission | Enrolling a student in some or all courses of one program, with a discount % (ভর্তি) |
| arc42 | A 12-section template for architecture documentation |
| Branch code | The 3-digit number (101–999) given to a branch; the first three digits of its receipts |
| C4 | A model of architecture diagrams at four zoom levels: context, container, component, code |
| Catalog | The branches and the programs with their courses and current fees; the only data in Redis |
| Daily collection | A branch's payments and reversals for one Bangladesh day, with totals and the net (দৈনিক collection) |
| Dhaka day | Midnight to midnight in Asia/Dhaka (UTC+6), that is 18:00 to 18:00 UTC |
| Discount % | 0 to 100 with at most two decimals, applied to the total fee and rounded half up |
| Due | Payable minus the sum of payments that were not reversed |
| Fee snapshot | Each course's fee, discount and payable saved on the student at admission |
| Idempotency-Key | A header with a unique value per submission; a repeat gets the first response |
| MADR | Markdown Architectural Decision Records, the ADR format used here |
| Net collection | Total collected minus total reversed in a daily collection |
| Payable | Total fee minus the total discount |
| Problem details | The RFC 9457 JSON error format the API uses |
| Receipt number | 10 digits: the branch code and a 7-digit per-branch sequence, for example `1010000001` |
| Reversal | Cancelling a wrong payment with a reason; the payment stays on record, its amount no longer counts |
| RTM | Requirements Traceability Matrix: each requirement linked to design, code and tests |
| Taka (৳) | Bangladeshi currency; every amount in the ledger is whole taka |
