
INSERT INTO MNU_Products
(
    Name, Description, Price, CategoryId,
    ImageUrl, HasSize, IsActive, RecordedBy, RecordedOn
)
VALUES
-- 1. Beverages (CategoryId: 1)
('Fresh Orange Juice', NULL, 120, 1, NULL, 0, 1, 'seed', GETDATE()),
('Mango Juice', NULL, 120, 1, NULL, 0, 1, 'seed', GETDATE()),
('Lemonade', NULL, 80, 1, NULL, 0, 1, 'seed', GETDATE()),
('Watermelon Juice', NULL, 100, 1, NULL, 0, 1, 'seed', GETDATE()),
('Cold Coffee', NULL, 150, 1, NULL, 0, 1, 'seed', GETDATE()),
('Chocolate Milkshake', NULL, 160, 1, NULL, 0, 1, 'seed', GETDATE()),
('Strawberry Milkshake', NULL, 160, 1, NULL, 0, 1, 'seed', GETDATE()),
('Mint Mojito', NULL, 120, 1, NULL, 0, 1, 'seed', GETDATE()),

-- 2. Fast Food (CategoryId: 6)
('Chicken Sandwich', NULL, 180, 6, NULL, 0, 1, 'seed', GETDATE()),
('Club Sandwich', NULL, 250, 6, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Shawarma', NULL, 150, 6, NULL, 0, 1, 'seed', GETDATE()),
('Beef Shawarma', NULL, 180, 6, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Submarine', NULL, 220, 6, NULL, 0, 1, 'seed', GETDATE()),
('French Fries', NULL, 120, 6, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Nuggets', NULL, 180, 6, NULL, 0, 1, 'seed', GETDATE()),
('Hot Dog', NULL, 150, 6, NULL, 0, 1, 'seed', GETDATE()),

-- 3. Kacchi (CategoryId: 7)
('Kacchi Biryani (Beef)', NULL, 350, 7, NULL, 0, 1, 'seed', GETDATE()),
('Kacchi Biryani (Mutton)', NULL, 450, 7, NULL, 0, 1, 'seed', GETDATE()),
('Special Kacchi Biryani', NULL, 550, 7, NULL, 0, 1, 'seed', GETDATE()),
('Kacchi Biryani (Half)', NULL, 200, 7, NULL, 0, 1, 'seed', GETDATE()),
('Kacchi Biryani (Full)', NULL, 350, 7, NULL, 0, 1, 'seed', GETDATE()),
('Mutton Kacchi with Borhani', NULL, 500, 7, NULL, 0, 1, 'seed', GETDATE()),
('Special Kacchi Platter', NULL, 650, 7, NULL, 0, 1, 'seed', GETDATE()),

-- 4. Chicken (CategoryId: 8)
('Chicken Curry', NULL, 180, 8, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Roast', NULL, 220, 8, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Masala', NULL, 200, 8, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Bhuna', NULL, 220, 8, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Tikka', NULL, 250, 8, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Jhal Fry', NULL, 220, 8, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Handi', NULL, 350, 8, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Do Pyaza', NULL, 230, 8, NULL, 0, 1, 'seed', GETDATE()),

-- 5. Burger (CategoryId: 9)
('Classic Chicken Burger', NULL, 180, 9, NULL, 0, 1, 'seed', GETDATE()),
('Crispy Chicken Burger', NULL, 220, 9, NULL, 0, 1, 'seed', GETDATE()),
('Spicy Chicken Burger', NULL, 220, 9, NULL, 0, 1, 'seed', GETDATE()),
('Beef Burger', NULL, 250, 9, NULL, 0, 1, 'seed', GETDATE()),
('Cheese Burger', NULL, 280, 9, NULL, 0, 1, 'seed', GETDATE()),
('Double Patty Burger', NULL, 350, 9, NULL, 0, 1, 'seed', GETDATE()),
('BBQ Chicken Burger', NULL, 250, 9, NULL, 0, 1, 'seed', GETDATE()),
('Zinger Burger', NULL, 280, 9, NULL, 0, 1, 'seed', GETDATE()),

-- 6. Pizza (CategoryId: 10)
('Margherita Pizza', NULL, 450, 10, NULL, 0, 1, 'seed', GETDATE()),
('Chicken BBQ Pizza', NULL, 550, 10, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Supreme Pizza', NULL, 650, 10, NULL, 0, 1, 'seed', GETDATE()),
('Beef Pepperoni Pizza', NULL, 650, 10, NULL, 0, 1, 'seed', GETDATE()),
('Cheese Burst Pizza', NULL, 600, 10, NULL, 0, 1, 'seed', GETDATE()),
('Four Cheese Pizza', NULL, 700, 10, NULL, 0, 1, 'seed', GETDATE()),
('Seafood Pizza', NULL, 750, 10, NULL, 0, 1, 'seed', GETDATE()),
('Mexican Pizza', NULL, 600, 10, NULL, 0, 1, 'seed', GETDATE()),

-- 7. Fried Chicken (CategoryId: 11)
('Crispy Fried Chicken', NULL, 180, 11, NULL, 0, 1, 'seed', GETDATE()),
('Spicy Fried Chicken', NULL, 200, 11, NULL, 0, 1, 'seed', GETDATE()),
('Korean Fried Chicken', NULL, 280, 11, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Wings', NULL, 220, 11, NULL, 0, 1, 'seed', GETDATE()),
('Buffalo Wings', NULL, 280, 11, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Strips', NULL, 180, 11, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Drumsticks', NULL, 220, 11, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Popcorn', NULL, 180, 11, NULL, 0, 1, 'seed', GETDATE()),

-- 8. Pasta (CategoryId: 12)
('Chicken Alfredo Pasta', NULL, 350, 12, NULL, 0, 1, 'seed', GETDATE()),
('Creamy Mushroom Pasta', NULL, 320, 12, NULL, 0, 1, 'seed', GETDATE()),
('Spaghetti Bolognese', NULL, 380, 12, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Carbonara', NULL, 380, 12, NULL, 0, 1, 'seed', GETDATE()),
('Mac and Cheese', NULL, 280, 12, NULL, 0, 1, 'seed', GETDATE()),
('Penne Arrabbiata', NULL, 300, 12, NULL, 0, 1, 'seed', GETDATE()),
('Seafood Pasta', NULL, 450, 12, NULL, 0, 1, 'seed', GETDATE()),
('White Sauce Pasta', NULL, 320, 12, NULL, 0, 1, 'seed', GETDATE()),

-- 9. Rice & Biryani (CategoryId: 13)
('Chicken Biryani', NULL, 250, 13, NULL, 0, 1, 'seed', GETDATE()),
('Beef Biryani', NULL, 320, 13, NULL, 0, 1, 'seed', GETDATE()),
('Mutton Biryani', NULL, 400, 13, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Fried Rice', NULL, 220, 13, NULL, 0, 1, 'seed', GETDATE()),
('Thai Fried Rice', NULL, 280, 13, NULL, 0, 1, 'seed', GETDATE()),
('Egg Fried Rice', NULL, 180, 13, NULL, 0, 1, 'seed', GETDATE()),
('Beef Tehari', NULL, 280, 13, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Pulao', NULL, 250, 13, NULL, 0, 1, 'seed', GETDATE()),

-- 10. Soup (CategoryId: 14)
('Thai Soup', NULL, 180, 14, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Corn Soup', NULL, 150, 14, NULL, 0, 1, 'seed', GETDATE()),
('Cream of Mushroom Soup', NULL, 200, 14, NULL, 0, 1, 'seed', GETDATE()),
('Hot and Sour Soup', NULL, 180, 14, NULL, 0, 1, 'seed', GETDATE()),
('Vegetable Soup', NULL, 120, 14, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Clear Soup', NULL, 150, 14, NULL, 0, 1, 'seed', GETDATE()),
('Seafood Soup', NULL, 250, 14, NULL, 0, 1, 'seed', GETDATE()),
('Tom Yum Soup', NULL, 220, 14, NULL, 0, 1, 'seed', GETDATE()),

-- 11. Salad (CategoryId: 15)
('Chicken Caesar Salad', NULL, 250, 15, NULL, 0, 1, 'seed', GETDATE()),
('Russian Salad', NULL, 180, 15, NULL, 0, 1, 'seed', GETDATE()),
('Greek Salad', NULL, 220, 15, NULL, 0, 1, 'seed', GETDATE()),
('Fresh Garden Salad', NULL, 120, 15, NULL, 0, 1, 'seed', GETDATE()),
('Fruit Salad', NULL, 180, 15, NULL, 0, 1, 'seed', GETDATE()),
('Thai Beef Salad', NULL, 280, 15, NULL, 0, 1, 'seed', GETDATE()),
('Coleslaw Salad', NULL, 100, 15, NULL, 0, 1, 'seed', GETDATE()),
('Cucumber Salad', NULL, 80, 15, NULL, 0, 1, 'seed', GETDATE()),

-- 12. Desserts (CategoryId: 16)
('Chocolate Cake', NULL, 180, 16, NULL, 0, 1, 'seed', GETDATE()),
('Red Velvet Cake', NULL, 220, 16, NULL, 0, 1, 'seed', GETDATE()),
('Chocolate Brownie', NULL, 150, 16, NULL, 0, 1, 'seed', GETDATE()),
('New York Cheesecake', NULL, 280, 16, NULL, 0, 1, 'seed', GETDATE()),
('Tiramisu', NULL, 300, 16, NULL, 0, 1, 'seed', GETDATE()),
('Chocolate Lava Cake', NULL, 250, 16, NULL, 0, 1, 'seed', GETDATE()),
('Vanilla Ice Cream', NULL, 100, 16, NULL, 0, 1, 'seed', GETDATE()),
('Chocolate Mousse', NULL, 180, 16, NULL, 0, 1, 'seed', GETDATE()),

-- 13. Set Menu (CategoryId: 17)
('Chicken Lunch Set', NULL, 250, 17, NULL, 0, 1, 'seed', GETDATE()),
('Beef Lunch Set', NULL, 320, 17, NULL, 0, 1, 'seed', GETDATE()),
('Fish Lunch Set', NULL, 220, 17, NULL, 0, 1, 'seed', GETDATE()),
('Kacchi Set Menu', NULL, 400, 17, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Fried Rice Set', NULL, 280, 17, NULL, 0, 1, 'seed', GETDATE()),
('Executive Lunch Set', NULL, 450, 17, NULL, 0, 1, 'seed', GETDATE()),
('Special Dinner Set', NULL, 500, 17, NULL, 0, 1, 'seed', GETDATE()),
('Family Combo Set', NULL, 1200, 17, NULL, 0, 1, 'seed', GETDATE()),

-- 14. Seafood (CategoryId: 18)
('Grilled Fish', NULL, 350, 18, NULL, 0, 1, 'seed', GETDATE()),
('Fried Pomfret', NULL, 300, 18, NULL, 0, 1, 'seed', GETDATE()),
('Prawn Masala', NULL, 380, 18, NULL, 0, 1, 'seed', GETDATE()),
('Garlic Butter Prawns', NULL, 450, 18, NULL, 0, 1, 'seed', GETDATE()),
('Fish and Chips', NULL, 320, 18, NULL, 0, 1, 'seed', GETDATE()),
('Grilled Salmon', NULL, 650, 18, NULL, 0, 1, 'seed', GETDATE()),
('Fish Curry', NULL, 250, 18, NULL, 0, 1, 'seed', GETDATE()),
('Seafood Platter', NULL, 850, 18, NULL, 0, 1, 'seed', GETDATE()),

-- 15. Chinese Cuisine (CategoryId: 19)
('Chicken Chow Mein', NULL, 220, 19, NULL, 0, 1, 'seed', GETDATE()),
('Beef Chow Mein', NULL, 280, 19, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Szechuan', NULL, 300, 19, NULL, 0, 1, 'seed', GETDATE()),
('Chinese Fried Rice', NULL, 220, 19, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Manchurian', NULL, 280, 19, NULL, 0, 1, 'seed', GETDATE()),
('Sweet and Sour Chicken', NULL, 280, 19, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Cashew Nut', NULL, 320, 19, NULL, 0, 1, 'seed', GETDATE()),
('Vegetable Chop Suey', NULL, 220, 19, NULL, 0, 1, 'seed', GETDATE()),

-- 16. Tea & Coffee (CategoryId: 20)
('Regular Milk Tea', NULL, 30, 20, NULL, 0, 1, 'seed', GETDATE()),
('Masala Tea', NULL, 60, 20, NULL, 0, 1, 'seed', GETDATE()),
('Green Tea', NULL, 50, 20, NULL, 0, 1, 'seed', GETDATE()),
('Lemon Tea', NULL, 40, 20, NULL, 0, 1, 'seed', GETDATE()),
('Black Coffee', NULL, 80, 20, NULL, 0, 1, 'seed', GETDATE()),
('Cappuccino', NULL, 150, 20, NULL, 0, 1, 'seed', GETDATE()),
('Cafe Latte', NULL, 160, 20, NULL, 0, 1, 'seed', GETDATE()),
('Espresso', NULL, 120, 20, NULL, 0, 1, 'seed', GETDATE()),
('Americano', NULL, 130, 20, NULL, 0, 1, 'seed', GETDATE()),
('Hot Chocolate', NULL, 150, 20, NULL, 0, 1, 'seed', GETDATE()),

-- 17. Kids Menu (CategoryId: 21)
('Kids Chicken Burger', NULL, 150, 21, NULL, 0, 1, 'seed', GETDATE()),
('Mini Chicken Pizza', NULL, 220, 21, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Nuggets with Fries', NULL, 180, 21, NULL, 0, 1, 'seed', GETDATE()),
('Kids Fried Rice', NULL, 160, 21, NULL, 0, 1, 'seed', GETDATE()),
('Mini Chicken Sandwich', NULL, 120, 21, NULL, 0, 1, 'seed', GETDATE()),
('Kids Pasta', NULL, 180, 21, NULL, 0, 1, 'seed', GETDATE()),
('Mini Pancakes', NULL, 120, 21, NULL, 0, 1, 'seed', GETDATE()),
('Kids Ice Cream', NULL, 80, 21, NULL, 0, 1, 'seed', GETDATE()),

-- 18. BBQ & Grill (CategoryId: 22)
('BBQ Chicken', NULL, 350, 22, NULL, 0, 1, 'seed', GETDATE()),
('Grilled Chicken', NULL, 320, 22, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Tikka', NULL, 250, 22, NULL, 0, 1, 'seed', GETDATE()),
('Chicken Reshmi Kebab', NULL, 280, 22, NULL, 0, 1, 'seed', GETDATE()),
('Beef Seekh Kebab', NULL, 320, 22, NULL, 0, 1, 'seed', GETDATE()),
('Mutton Boti Kebab', NULL, 380, 22, NULL, 0, 1, 'seed', GETDATE()),
('Grilled Beef Steak', NULL, 650, 22, NULL, 0, 1, 'seed', GETDATE()),
('BBQ Chicken Wings', NULL, 280, 22, NULL, 0, 1, 'seed', GETDATE());

