using Common.Constants;
using Common.Contracts.Errors;
using Common.Enums;
using Common.Exceptions;
using housing_scheme_tracker_bal.Validation;
using Shouldly;

namespace housing_scheme_tracker_bal_tests;

public sealed class SchemeValidatorTests
{
    private static SchemeInput Valid(
        String? name = "Riverside Quarter",
        String? addressLine1 = "12 Wharf Road",
        String? addressLine2 = null,
        String? town = "Leeds",
        String? postcode = "LS1 4AP",
        Dictionary<Tenure, TenureInput>? tenures = null) =>
        new(name, addressLine1, addressLine2, town, postcode, tenures ?? new Dictionary<Tenure, TenureInput>
        {
            [Tenure.SocialRent] = new(20, 150_000m),
            [Tenure.AffordableRent] = new(10, 180_000m),
            [Tenure.SharedOwnership] = new(15, 250_000m),
            [Tenure.MarketSale] = new(55, 320_000m),
        });

    private static IReadOnlyList<FieldError> ErrorsFor(SchemeInput input) =>
        Should.Throw<ValidationFailedException>(() => SchemeValidator.Validate(input)).Fields!;

    [Fact]
    public void Valid_input_is_accepted_and_normalised()
    {
        ValidSchemeDetails details = SchemeValidator.Validate(Valid(
            name: "  Riverside Quarter  ",
            addressLine2: "   ",
            town: " Leeds ",
            postcode: "ls14ap"));

        details.Name.ShouldBe("Riverside Quarter");
        details.AddressLine2.ShouldBeNull();
        details.Town.ShouldBe("Leeds");
        details.Postcode.ShouldBe("LS1 4AP");
        details.Tenures.MarketSale.Homes.ShouldBe(55);
        details.Tenures.MarketSale.AverageValue.ShouldBe(320_000m);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void V01_name_is_required(String? name)
    {
        FieldError error = ErrorsFor(Valid(name: name)).ShouldHaveSingleItem();

        error.Field.ShouldBe("name");
        error.Rule.ShouldBe(ValidationRules.NameRequired);
        error.Message.ShouldBe("Enter a scheme name.");
    }

    [Fact]
    public void V02_name_may_be_150_characters_but_not_151()
    {
        SchemeValidator.Validate(Valid(name: new String('a', 150))).Name.Length.ShouldBe(150);

        ErrorsFor(Valid(name: new String('a', 151))).ShouldHaveSingleItem().Rule.ShouldBe(ValidationRules.NameTooLong);
    }

    [Fact]
    public void V04_address_line_1_is_required()
    {
        FieldError error = ErrorsFor(Valid(addressLine1: " ")).ShouldHaveSingleItem();

        error.Field.ShouldBe("addressLine1");
        error.Rule.ShouldBe(ValidationRules.AddressLine1Required);
    }

    [Fact]
    public void V05_and_V06_address_lengths_are_limited()
    {
        IReadOnlyList<FieldError> errors = ErrorsFor(Valid(
            addressLine1: new String('a', 101),
            addressLine2: new String('b', 101),
            town: new String('c', 61)));

        errors.Select(e => (e.Field, e.Rule)).ShouldBe(
        [
            ("addressLine1", ValidationRules.AddressLineTooLong),
            ("addressLine2", ValidationRules.AddressLineTooLong),
            ("town", ValidationRules.TownTooLong),
        ]);
    }

    [Fact]
    public void Address_line_2_and_town_are_optional()
    {
        ValidSchemeDetails details = SchemeValidator.Validate(Valid(addressLine2: null, town: null));

        details.Town.ShouldBeNull();
    }

    [Fact]
    public void V07_postcode_is_required()
    {
        ErrorsFor(Valid(postcode: "")).ShouldHaveSingleItem().Rule.ShouldBe(ValidationRules.PostcodeRequired);
    }

    [Theory]
    [InlineData("SW1A 1AA", "SW1A 1AA")]
    [InlineData("sw1a1aa", "SW1A 1AA")]
    [InlineData("M1 1AE", "M1 1AE")]
    [InlineData("B33 8TH", "B33 8TH")]
    [InlineData("CR2 6XH", "CR2 6XH")]
    [InlineData("DN55 1PT", "DN55 1PT")]
    [InlineData("W1A 0AX", "W1A 0AX")]
    [InlineData("ec1a  1bb", "EC1A 1BB")]
    [InlineData("gir 0aa", "GIR 0AA")]
    public void V08_valid_postcodes_are_normalised(String input, String expected)
    {
        Postcode.Normalise(input).ShouldBe(expected);
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("SW1A")]
    [InlineData("SW1A 1A")]
    [InlineData("1SW 1AA")]
    [InlineData("SW1A 1AAA")]
    [InlineData("ABC1 1AA")]
    public void V08_invalid_postcodes_are_rejected(String postcode)
    {
        FieldError error = ErrorsFor(Valid(postcode: postcode)).ShouldHaveSingleItem();

        error.Rule.ShouldBe(ValidationRules.PostcodeInvalid);
        error.Message.ShouldBe("Enter a valid UK postcode, for example SW1A 1AA.");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(10_001)]
    [InlineData(2.5)]
    public void V09_homes_must_be_a_whole_number_from_0_to_10000(Double homes)
    {
        FieldError error = ErrorsFor(Valid(tenures: new Dictionary<Tenure, TenureInput>
        {
            [Tenure.SocialRent] = new((Decimal)homes, 150_000m),
        })).ShouldHaveSingleItem();

        error.Field.ShouldBe("tenures.socialRent.homes");
        error.Rule.ShouldBe(ValidationRules.HomesOutOfRange);
        error.Message.ShouldBe("Number of homes must be a whole number between 0 and 10,000.");
    }

    [Fact]
    public void V09_10000_homes_is_allowed()
    {
        SchemeValidator.Validate(Valid(tenures: new Dictionary<Tenure, TenureInput>
        {
            [Tenure.MarketSale] = new(10_000, 1m),
        })).Tenures.MarketSale.Homes.ShouldBe(10_000);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("10000000.01")]
    [InlineData("150000.005")]
    public void V10_average_value_must_be_between_0_and_10_million_with_pence_at_most(String value)
    {
        FieldError error = ErrorsFor(Valid(tenures: new Dictionary<Tenure, TenureInput>
        {
            [Tenure.MarketSale] = new(5, Decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture)),
        })).ShouldHaveSingleItem();

        error.Field.ShouldBe("tenures.marketSale.averageValue");
        error.Rule.ShouldBe(ValidationRules.AverageValueOutOfRange);
    }

    [Fact]
    public void V10_ten_million_exactly_is_allowed()
    {
        SchemeValidator.Validate(Valid(tenures: new Dictionary<Tenure, TenureInput>
        {
            [Tenure.MarketSale] = new(1, 10_000_000.00m),
        })).Tenures.MarketSale.AverageValue.ShouldBe(10_000_000m);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public void V11_average_value_is_required_when_there_are_homes(Int32? value)
    {
        FieldError error = ErrorsFor(Valid(tenures: new Dictionary<Tenure, TenureInput>
        {
            [Tenure.SharedOwnership] = new(10, value),
        })).ShouldHaveSingleItem();

        error.Field.ShouldBe("tenures.sharedOwnership.averageValue");
        error.Rule.ShouldBe(ValidationRules.AverageValueRequired);
        error.Message.ShouldBe("Enter an average value for Shared ownership.");
    }

    [Fact]
    public void Average_value_is_ignored_and_stored_as_0_when_there_are_no_homes()
    {
        ValidSchemeDetails details = SchemeValidator.Validate(Valid(tenures: new Dictionary<Tenure, TenureInput>
        {
            [Tenure.SocialRent] = new(0, 99_999_999m),
            [Tenure.MarketSale] = new(null, null),
        }));

        details.Tenures.SocialRent.AverageValue.ShouldBe(0m);
        details.Tenures.MarketSale.Homes.ShouldBe(0);
    }

    [Fact]
    public void Missing_tenures_count_as_no_homes()
    {
        ValidSchemeDetails details = SchemeValidator.Validate(Valid(tenures: []));

        details.Tenures.SocialRent.Homes.ShouldBe(0);
        details.Tenures.MarketSale.Homes.ShouldBe(0);
    }

    [Fact]
    public void Every_failing_field_is_reported_together()
    {
        IReadOnlyList<FieldError> errors = ErrorsFor(new SchemeInput(
            Name: "",
            AddressLine1: "",
            AddressLine2: null,
            Town: null,
            Postcode: "nope",
            Tenures: new Dictionary<Tenure, TenureInput>
            {
                [Tenure.SocialRent] = new(-5, null),
                [Tenure.MarketSale] = new(10, null),
            }));

        errors.Select(e => e.Rule).ShouldBe(
        [
            ValidationRules.NameRequired,
            ValidationRules.AddressLine1Required,
            ValidationRules.PostcodeInvalid,
            ValidationRules.HomesOutOfRange,
            ValidationRules.AverageValueRequired,
        ]);
    }

    [Fact]
    public void TryValidate_returns_null_and_collects_errors_without_throwing()
    {
        List<FieldError> errors = [];

        ValidSchemeDetails? details = SchemeValidator.TryValidate(Valid(name: null), errors);

        details.ShouldBeNull();
        errors.ShouldHaveSingleItem();
    }
}
