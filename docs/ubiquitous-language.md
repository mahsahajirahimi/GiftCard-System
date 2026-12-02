
# Ubiquitous Language

GiftCard is a platform for purchasing and delivering digital gift cards.

| Term | Definition |
|---|---|
| Customer | A registered user purchasing gift cards. |
| GiftCardProduct | A catalog product with a price and face value. |
| Cart | Products selected before checkout. |
| Order | A purchase with fixed prices and quantities. |
| Payment | An attempt to pay for an order. |
| GiftCard | A unique digital card issued after payment. |
| LoyaltyAccount | Tracks earned, reserved, and redeemed points. |
| LoyaltyPoints | Rewards used for future discounts. |

## Key Distinctions

- A GiftCardProduct is sold in the catalog; a GiftCard is issued after purchase.
- An Order may have multiple payment attempts but can only be fulfilled once.
- All monetary values use USD.
- Each bounded context owns its domain model and business rules.
