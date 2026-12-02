
# Ubiquitous Language

GiftCard is a platform for purchasing and delivering digital gift cards.

| Term | Definition |
|---|---|
| Customer | A registered user purchasing gift cards. |
| GiftCardProduct | A catalog product with a price and face value. |
| Cart | Products selected before checkout. |
| Order | A purchase with fixed prices and quantities. |
| Payment | A payment attempt associated with an order. |
| GiftCard | A unique digital card issued after payment. |
| LoyaltyAccount | Tracks customer reward points. |
| LoyaltyPoints | Rewards used for future discounts. |

## Key Principles

- All monetary values use USD.
- Order prices are fixed at checkout.
- Each bounded context owns its domain model.
- Business rules are enforced by domain aggregates.
- An order may have multiple payment attempts but can only be fulfilled once.
- Gift cards are issued only after successful payment.
