-- Display units (P-001). One row at most. No row means kilograms and kilometres.
-- The store keeps each value in its canonical unit, so a change here changes no other row.
CREATE TABLE display_setting (
    id INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    weight_unit TEXT NOT NULL CHECK (weight_unit IN ('kg', 'lb')),
    distance_unit TEXT NOT NULL CHECK (distance_unit IN ('km', 'mi'))
) STRICT;
