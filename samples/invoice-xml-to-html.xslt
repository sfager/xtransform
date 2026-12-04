<?xml version="1.0" encoding="UTF-8"?>
<xsl:stylesheet
    version="2.0"
    xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
    xmlns:xs="http://www.w3.org/2001/XMLSchema"
    xmlns:f="urn:example:invoice-functions"
    exclude-result-prefixes="xs f">

    <xsl:output
        method="html"
        version="5"
        encoding="UTF-8"
        indent="yes"/>

    <!-- ================================================ -->
    <!-- Parameters                                        -->
    <!-- ================================================ -->

    <xsl:param name="ShowProductIDs"
               as="xs:boolean"
               select="true()"/>

    <xsl:param name="ShowShippingAddress"
               as="xs:boolean"
               select="true()"/>

    <xsl:param name="CurrencySymbol"
               as="xs:string"
               select="'$'"/>

    <!-- ================================================ -->
    <!-- Reusable functions                                -->
    <!-- ================================================ -->

    <xsl:function name="f:money" as="xs:string">
        <xsl:param name="amount" as="xs:decimal"/>

        <xsl:sequence select="
            concat(
                '$',
                format-number($amount, '#,##0.00')
            )
        "/>
    </xsl:function>

    <xsl:function name="f:line-total" as="xs:decimal">
        <xsl:param name="item" as="element(Item)"/>

        <xsl:sequence select="
            xs:decimal($item/Quantity)
            * xs:decimal($item/UnitPrice)
        "/>
    </xsl:function>

    <xsl:function name="f:status-class" as="xs:string">
        <xsl:param name="status" as="xs:string"/>

        <xsl:sequence select="
            if (lower-case($status) = 'paid')
            then 'status-paid'
            else if (lower-case($status) = 'overdue')
            then 'status-overdue'
            else 'status-unpaid'
        "/>
    </xsl:function>

    <!-- ================================================ -->
    <!-- Main template                                     -->
    <!-- ================================================ -->

    <xsl:template match="/Invoice">

        <html lang="en">

            <head>

                <meta charset="UTF-8"/>

                <meta name="viewport"
                      content="width=device-width, initial-scale=1.0"/>

                <title>
                    <xsl:value-of select="
                        concat('Invoice ', InvoiceNumber)
                    "/>
                </title>

                <style>

                    * {
                        box-sizing: border-box;
                    }

                    body {
                        margin: 0;
                        padding: 30px;
                        background: #f1f5f9;
                        color: #1e293b;
                        font-family: Arial, Helvetica, sans-serif;
                        font-size: 14px;
                    }

                    .invoice-container {
                        max-width: 1050px;
                        margin: auto;
                        padding: 45px;
                        background: white;
                        border-radius: 8px;
                        box-shadow: 0 4px 20px
                            rgba(0, 0, 0, 0.06);
                    }

                    .invoice-header {
                        display: flex;
                        justify-content: space-between;
                        align-items: flex-start;
                        border-bottom: 2px solid #e2e8f0;
                        padding-bottom: 30px;
                    }

                    .company-name {
                        font-size: 24px;
                        font-weight: bold;
                        color: #0f172a;
                    }

                    .invoice-title {
                        font-size: 34px;
                        font-weight: bold;
                        text-align: right;
                        color: #0f172a;
                    }

                    .invoice-number {
                        color: #64748b;
                        margin-top: 8px;
                    }

                    .status {
                        display: inline-block;
                        padding: 7px 15px;
                        margin-top: 12px;
                        border-radius: 20px;
                        font-weight: bold;
                    }

                    .status-paid {
                        background: #dcfce7;
                        color: #166534;
                    }

                    .status-unpaid {
                        background: #fef3c7;
                        color: #92400e;
                    }

                    .status-overdue {
                        background: #fee2e2;
                        color: #991b1b;
                    }

                    .address-section {
                        display: grid;
                        grid-template-columns: 1fr 1fr;
                        gap: 30px;
                        margin: 35px 0;
                    }

                    .address-title {
                        margin-bottom: 12px;
                        font-weight: bold;
                        color: #64748b;
                        text-transform: uppercase;
                        font-size: 12px;
                    }

                    .address-name {
                        font-weight: bold;
                        margin-bottom: 6px;
                    }

                    .invoice-details {
                        display: grid;
                        grid-template-columns: repeat(3, 1fr);
                        gap: 15px;
                        padding: 20px;
                        background: #f8fafc;
                        border-radius: 6px;
                        margin-bottom: 35px;
                    }

                    .detail-label {
                        color: #64748b;
                        font-size: 12px;
                        margin-bottom: 5px;
                    }

                    .detail-value {
                        font-weight: bold;
                    }

                    table {
                        width: 100%;
                        border-collapse: collapse;
                        margin-top: 15px;
                    }

                    th {
                        background: #f1f5f9;
                        color: #475569;
                        text-align: left;
                        padding: 14px 10px;
                        font-size: 12px;
                        text-transform: uppercase;
                    }

                    td {
                        padding: 16px 10px;
                        border-bottom: 1px solid #e2e8f0;
                    }

                    .numeric {
                        text-align: right;
                        white-space: nowrap;
                    }

                    .product-id {
                        display: block;
                        margin-top: 5px;
                        color: #94a3b8;
                        font-size: 12px;
                    }

                    .totals-container {
                        display: flex;
                        justify-content: flex-end;
                        margin-top: 30px;
                    }

                    .totals {
                        width: 330px;
                    }

                    .total-row {
                        display: flex;
                        justify-content: space-between;
                        padding: 9px 0;
                    }

                    .grand-total {
                        border-top: 2px solid #0f172a;
                        margin-top: 10px;
                        padding-top: 18px;
                        font-size: 20px;
                        font-weight: bold;
                    }

                    .payment-info {
                        margin-top: 45px;
                        padding-top: 25px;
                        border-top: 1px solid #e2e8f0;
                        color: #64748b;
                    }

                    .footer {
                        margin-top: 35px;
                        text-align: center;
                        color: #94a3b8;
                        font-size: 12px;
                    }

                    .print-button {
                        display: inline-block;
                        margin-bottom: 20px;
                        padding: 10px 18px;
                        border: none;
                        border-radius: 5px;
                        background: #2563eb;
                        color: white;
                        cursor: pointer;
                        font-size: 14px;
                    }

                    @media print {
                        body {
                            background: white;
                            padding: 0;
                        }

                        .invoice-container {
                            box-shadow: none;
                            max-width: none;
                            padding: 20px;
                        }

                        .print-button {
                            display: none;
                        }
                    }

                    @media (max-width: 650px) {
                        body {
                            padding: 10px;
                        }

                        .invoice-container {
                            padding: 20px;
                        }

                        .invoice-header {
                            flex-direction: column;
                            gap: 20px;
                        }

                        .invoice-title {
                            text-align: left;
                        }

                        .address-section {
                            grid-template-columns: 1fr;
                        }

                        .invoice-details {
                            grid-template-columns: 1fr;
                        }

                        table {
                            font-size: 12px;
                        }
                    }

                </style>

            </head>

            <body>

                <div class="invoice-container">

                    <button
                        type="button"
                        class="print-button"
                        onclick="window.print()">
                        Print Invoice
                    </button>

                    <!-- ================================= -->
                    <!-- Invoice header                     -->
                    <!-- ================================= -->

                    <div class="invoice-header">

                        <div>

                            <div class="company-name">
                                <xsl:value-of
                                    select="Seller/CompanyName"/>
                            </div>

                            <div>
                                <xsl:value-of select="Seller/Street"/>
                            </div>

                            <div>
                                <xsl:value-of
                                    select="concat(
                                        Seller/City,
                                        ', ',
                                        Seller/State,
                                        ' ',
                                        Seller/PostalCode
                                    )"/>
                            </div>

                            <div>
                                <xsl:value-of select="Seller/Email"/>
                            </div>

                            <div>
                                <xsl:value-of select="Seller/Phone"/>
                            </div>

                        </div>

                        <div>

                            <div class="invoice-title">
                                INVOICE
                            </div>

                            <div class="invoice-number">
                                <xsl:value-of select="InvoiceNumber"/>
                            </div>

                            <span>

                                <xsl:attribute name="class">
                                    <xsl:value-of select="
                                        concat(
                                            'status ',
                                            f:status-class(string(Status))
                                        )
                                    "/>
                                </xsl:attribute>

                                <xsl:value-of select="Status"/>

                            </span>

                        </div>

                    </div>

                    <!-- ================================= -->
                    <!-- Billing and shipping addresses    -->
                    <!-- ================================= -->

                    <div class="address-section">

                        <div>

                            <div class="address-title">
                                Bill To
                            </div>

                            <div class="address-name">
                                <xsl:value-of
                                    select="Customer/CompanyName"/>
                            </div>

                            <div>
                                <xsl:value-of
                                    select="Customer/ContactName"/>
                            </div>

                            <div>
                                <xsl:value-of
                                    select="BillingAddress/Street"/>
                            </div>

                            <div>
                                <xsl:value-of
                                    select="concat(
                                        BillingAddress/City,
                                        ', ',
                                        BillingAddress/State,
                                        ' ',
                                        BillingAddress/PostalCode
                                    )"/>
                            </div>

                            <div>
                                <xsl:value-of
                                    select="BillingAddress/Country"/>
                            </div>

                            <div>
                                <xsl:value-of select="Customer/Email"/>
                            </div>

                        </div>

                        <xsl:if test="$ShowShippingAddress">

                            <div>

                                <div class="address-title">
                                    Ship To
                                </div>

                                <div class="address-name">
                                    <xsl:value-of
                                        select="Customer/CompanyName"/>
                                </div>

                                <div>
                                    <xsl:value-of
                                        select="ShippingAddress/Street"/>
                                </div>

                                <div>
                                    <xsl:value-of
                                        select="concat(
                                            ShippingAddress/City,
                                            ', ',
                                            ShippingAddress/State,
                                            ' ',
                                            ShippingAddress/PostalCode
                                        )"/>
                                </div>

                                <div>
                                    <xsl:value-of
                                        select="ShippingAddress/Country"/>
                                </div>

                            </div>

                        </xsl:if>

                    </div>

                    <!-- ================================= -->
                    <!-- Invoice metadata                   -->
                    <!-- ================================= -->

                    <div class="invoice-details">

                        <div>
                            <div class="detail-label">
                                Invoice Date
                            </div>

                            <div class="detail-value">
                                <xsl:value-of select="
                                    format-date(
                                        xs:date(InvoiceDate),
                                        '[MNn] [D], [Y]'
                                    )
                                "/>
                            </div>
                        </div>

                        <div>
                            <div class="detail-label">
                                Due Date
                            </div>

                            <div class="detail-value">
                                <xsl:value-of select="
                                    format-date(
                                        xs:date(DueDate),
                                        '[MNn] [D], [Y]'
                                    )
                                "/>
                            </div>
                        </div>

                        <div>
                            <div class="detail-label">
                                Purchase Order
                            </div>

                            <div class="detail-value">
                                <xsl:value-of
                                    select="PurchaseOrderNumber"/>
                            </div>
                        </div>

                        <div>
                            <div class="detail-label">
                                Payment Terms
                            </div>

                            <div class="detail-value">
                                <xsl:value-of select="PaymentTerms"/>
                            </div>
                        </div>

                        <div>
                            <div class="detail-label">
                                Customer ID
                            </div>

                            <div class="detail-value">
                                <xsl:value-of
                                    select="Customer/CustomerID"/>
                            </div>
                        </div>

                        <div>
                            <div class="detail-label">
                                Currency
                            </div>

                            <div class="detail-value">
                                <xsl:value-of select="Currency"/>
                            </div>
                        </div>

                    </div>

                    <!-- ================================= -->
                    <!-- Invoice line items                 -->
                    <!-- ================================= -->

                    <h3>Invoice Details</h3>

                    <table>

                        <thead>
                            <tr>
                                <th>Description</th>
                                <th class="numeric">Quantity</th>
                                <th class="numeric">Unit Price</th>
                                <th class="numeric">Amount</th>
                            </tr>
                        </thead>

                        <tbody>

                            <xsl:for-each select="Items/Item">

                                <xsl:sort
                                    select="Description"
                                    order="ascending"/>

                                <tr>

                                    <td>

                                        <strong>
                                            <xsl:value-of
                                                select="Description"/>
                                        </strong>

                                        <xsl:if test="$ShowProductIDs">

                                            <span class="product-id">
                                                SKU:
                                                <xsl:value-of
                                                    select="ProductID"/>
                                            </span>

                                        </xsl:if>

                                    </td>

                                    <td class="numeric">
                                        <xsl:value-of select="Quantity"/>
                                    </td>

                                    <td class="numeric">
                                        <xsl:value-of select="
                                            concat(
                                                $CurrencySymbol,
                                                format-number(
                                                    xs:decimal(UnitPrice),
                                                    '#,##0.00'
                                                )
                                            )
                                        "/>
                                    </td>

                                    <td class="numeric">
                                        <xsl:value-of select="
                                            f:money(f:line-total(.))
                                        "/>
                                    </td>

                                </tr>

                            </xsl:for-each>

                        </tbody>

                    </table>

                    <!-- ================================= -->
                    <!-- Invoice totals                     -->
                    <!-- ================================= -->

                    <div class="totals-container">

                        <div class="totals">

                            <div class="total-row">
                                <span>Subtotal</span>

                                <strong>
                                    <xsl:value-of
                                        select="f:money(xs:decimal(Totals/Subtotal))"/>
                                </strong>
                            </div>

                            <div class="total-row">
                                <span>Shipping</span>

                                <strong>
                                    <xsl:value-of
                                        select="f:money(xs:decimal(Totals/ShippingCost))"/>
                                </strong>
                            </div>

                            <div class="total-row">
                                <span>
                                    Tax (
                                    <xsl:value-of
                                        select="Totals/TaxRate"/>%
                                    )
                                </span>

                                <strong>
                                    <xsl:value-of
                                        select="f:money(xs:decimal(Totals/TaxAmount))"/>
                                </strong>
                            </div>

                            <div class="total-row grand-total">
                                <span>Total Due</span>

                                <span>
                                    <xsl:value-of
                                        select="f:money(xs:decimal(Totals/GrandTotal))"/>
                                </span>
                            </div>

                        </div>

                    </div>

                    <!-- ================================= -->
                    <!-- Payment information                -->
                    <!-- ================================= -->

                    <div class="payment-info">

                        <strong>Payment Information</strong>

                        <p>
                            Payment Terms:
                            <xsl:value-of select="PaymentTerms"/>.
                        </p>

                        <p>
                            Please reference invoice
                            <strong>
                                <xsl:value-of select="InvoiceNumber"/>
                            </strong>
                            when submitting payment.
                        </p>

                    </div>

                    <div class="footer">
                        Thank you for your business!
                    </div>

                </div>

            </body>

        </html>

    </xsl:template>

</xsl:stylesheet>
