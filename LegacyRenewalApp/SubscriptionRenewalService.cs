using System;

namespace LegacyRenewalApp
{
    public class SubscriptionRenewalService
    {
        private readonly CustomerRepository _customerRepository;
        private readonly SubscriptionPlanRepository _planRepository;
        private readonly RenewalRequestValidator _validator;
        private readonly RenewalInputNormalizer _inputNormalizer;
        private readonly RenewalDataLoader _dataLoader;
        private readonly CustomerEligibilityChecker _eligibilityChecker;
        private readonly BaseAmountCalculator _baseAmountCalculator;
        private readonly DiscountCalculator _discountCalculator;
        private readonly SubtotalCalculator _subtotalCalculator;
        private readonly PremiumSupportFeeCalculator _premiumSupportFeeCalculator;
        private readonly PaymentFeeCalculator _paymentFeeCalculator;
        private readonly TaxCalculator _taxCalculator;
        private readonly FinalAmountCalculator _finalAmountCalculator;
        private readonly RenewalInvoiceFactory _invoiceFactory;
        private readonly IBillingGateway _billingGateway;




        public SubscriptionRenewalService()
{
        _customerRepository = new CustomerRepository();
        _planRepository = new SubscriptionPlanRepository();
        _validator = new RenewalRequestValidator();
        _inputNormalizer = new RenewalInputNormalizer();
        _dataLoader = new RenewalDataLoader(_customerRepository, _planRepository);
        _eligibilityChecker = new CustomerEligibilityChecker();
        _baseAmountCalculator = new BaseAmountCalculator();
        _discountCalculator = new DiscountCalculator();
        _subtotalCalculator = new SubtotalCalculator();
        _premiumSupportFeeCalculator = new PremiumSupportFeeCalculator();
        _paymentFeeCalculator = new PaymentFeeCalculator();
        _taxCalculator = new TaxCalculator();
        _finalAmountCalculator = new FinalAmountCalculator();
        _invoiceFactory = new RenewalInvoiceFactory();
        _billingGateway = new LegacyBillingGatewayAdapter();



}

        public SubscriptionRenewalService(
        CustomerRepository customerRepository,
        SubscriptionPlanRepository planRepository,
        RenewalRequestValidator validator,
        RenewalInputNormalizer inputNormalizer,
        RenewalDataLoader dataLoader,
        CustomerEligibilityChecker eligibilityChecker,
        BaseAmountCalculator baseAmountCalculator,
        DiscountCalculator discountCalculator
        IBillingGateway billingGateway)




{
        _customerRepository = customerRepository;
        _planRepository = planRepository;
        _validator = validator;
        _inputNormalizer = inputNormalizer;
        _dataLoader = dataLoader;
        _eligibilityChecker = eligibilityChecker;
        _baseAmountCalculator = baseAmountCalculator;
        _discountCalculator = discountCalculator;
        _subtotalCalculator = subtotalCalculator;
        _premiumSupportFeeCalculator = premiumSupportFeeCalculator;
        _paymentFeeCalculator = paymentFeeCalculator;
        _taxCalculator = taxCalculator;
        _finalAmountCalculator = finalAmountCalculator;
        _invoiceFactory = invoiceFactory;
        _billingGateway = billingGateway;



}

        public RenewalInvoice CreateRenewalInvoice(
            int customerId,
            string planCode,
            int seatCount,
            string paymentMethod,
            bool includePremiumSupport,
            bool useLoyaltyPoints)
        {
            _validator.Validate(customerId, planCode, seatCount, paymentMethod);

            string normalizedPlanCode = _inputNormalizer.NormalizePlanCode(planCode);
            string normalizedPaymentMethod = _inputNormalizer.NormalizePaymentMethod(paymentMethod);

            var customer = _dataLoader.LoadCustomer(customerId);
            var plan = _dataLoader.LoadPlan(normalizedPlanCode);

            _eligibilityChecker.EnsureCanRenew(customer);

            decimal baseAmount = _baseAmountCalculator.Calculate(plan, seatCount);

            var discountResult = _discountCalculator.Calculate(
            customer,
            plan,
            seatCount,
            useLoyaltyPoints,
            baseAmount);

            decimal discountAmount = discountResult.DiscountAmount;
            string notes = discountResult.Notes;


            var subtotalResult = _subtotalCalculator.Calculate(baseAmount, discountAmount, notes);
            decimal subtotalAfterDiscount = subtotalResult.SubtotalAfterDiscount;
            notes = subtotalResult.Notes;

            var supportFeeResult = _premiumSupportFeeCalculator.Calculate(includePremiumSupport, normalizedPlanCode, notes);
            decimal supportFee = supportFeeResult.SupportFee;
            notes = supportFeeResult.Notes;

            var paymentFeeResult = _paymentFeeCalculator.Calculate(
            normalizedPaymentMethod,
            subtotalAfterDiscount,
            supportFee,
            notes);

            decimal paymentFee = paymentFeeResult.PaymentFee;
            notes = paymentFeeResult.Notes;





            var taxResult = _taxCalculator.Calculate(customer, subtotalAfterDiscount, supportFee, paymentFee);
            decimal taxAmount = taxResult.TaxAmount;



            var finalAmountResult = _finalAmountCalculator.Calculate(
                subtotalAfterDiscount,
                supportFee,
                paymentFee,
                taxAmount,
                notes);

            decimal finalAmount = finalAmountResult.FinalAmount;
            notes = finalAmountResult.Notes;



            var invoice = _invoiceFactory.Create(
                customerId,
                customer,
                normalizedPlanCode,
                normalizedPaymentMethod,
                seatCount,
                baseAmount,
                discountAmount,
                supportFee,
                paymentFee,
                taxAmount,
                finalAmount,
                notes);



            _billingGateway.SaveInvoice(invoice);


            if (!string.IsNullOrWhiteSpace(customer.Email))
            {
                string subject = "Subscription renewal invoice";
                string body =
                    $"Hello {customer.FullName}, your renewal for plan {normalizedPlanCode} " +
                    $"has been prepared. Final amount: {invoice.FinalAmount:F2}.";

                _billingGateway.SendEmail(customer.Email, subject, body);
            }

            return invoice;
        }
    }
}