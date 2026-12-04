<?xml version="1.0" encoding="UTF-8"?>
<xsl:stylesheet
    version="2.0"
    xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
    xmlns:xs="http://www.w3.org/2001/XMLSchema"
    xmlns:pidx="http://www.api.org/pidXML"
    xmlns:f="urn:example:pidx-functions"
    exclude-result-prefixes="xs f">

    <xsl:output
        method="xml"
        version="1.0"
        encoding="UTF-8"
        indent="yes"/>

    <!-- ================================================ -->
    <!-- Configurable seller information                   -->
    <!-- ================================================ -->

    <xsl:param name="SellerID" as="xs:string"
               select="'SELLER-1001'"/>

    <xsl:param name="SellerName" as="xs:string"
               select="'Industrial Supply Company'"/>

    <xsl:param name="SellerStreet" as="xs:string"
               select="'500 Industrial Parkway'"/>

    <xsl:param name="SellerCity" as="xs:string"
               select="'Greenville'"/>

    <xsl:param name="SellerState" as="xs:string"
               select="'SC'"/>

    <xsl:param name="SellerPostalCode" as="xs:string"
               select="'29601'"/>

    <xsl:param name="SellerCountry" as="xs:string"
               select="'USA'"/>

    <!-- ================================================ -->
    <!-- Reusable calculation functions                    -->
    <!-- ================================================ -->

    <xsl:function name="f:line-total" as="xs:decimal">
        <xsl:param name="item" as="element(Item)"/>

        <xsl:sequence select="
            xs:decimal($item/Quantity)
            * xs:decimal($item/UnitPrice)
        "/>
    </xsl:function>

    <xsl:function name="f:subtotal" as="xs:decimal">
        <xsl:param name="items" as="element(Item)*"/>

        <xsl:sequence select="
            sum(
                for $item in $items
                return f:line-total($item)
            )
        "/>
    </xsl:function>

    <xsl:function name="f:tax" as="xs:decimal">
        <xsl:param name="subtotal" as="xs:decimal"/>
        <xsl:param name="rate" as="xs:decimal"/>

        <xsl:sequence select="
            round-half-to-even($subtotal * $rate, 2)
        "/>
    </xsl:function>

    <xsl:function name="f:money" as="xs:decimal">
        <xsl:param name="amount" as="xs:decimal"/>

        <xsl:sequence select="
            round-half-to-even($amount, 2)
        "/>
    </xsl:function>

    <!-- ================================================ -->
    <!-- Main transformation                               -->
    <!-- ================================================ -->

    <xsl:template match="/PurchaseOrder">

        <xsl:variable name="items"
                      as="element(Item)*"
                      select="Items/Item"/>

        <xsl:variable name="subtotal"
                      as="xs:decimal"
                      select="f:subtotal($items)"/>

        <xsl:variable name="shipping"
                      as="xs:decimal"
                      select="xs:decimal(ShippingCost)"/>

        <xsl:variable name="taxRate"
                      as="xs:decimal"
                      select="xs:decimal(TaxRate)"/>

        <xsl:variable name="taxAmount"
                      as="xs:decimal"
                      select="f:tax($subtotal, $taxRate)"/>

        <xsl:variable name="invoiceTotal"
                      as="xs:decimal"
                      select="$subtotal + $shipping + $taxAmount"/>

        <!-- ============================================ -->
        <!-- PIDX Invoice document                         -->
        <!-- ============================================ -->

        <pidx:Invoice
            xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
            xsi:schemaLocation="
                http://www.api.org/pidXML Invoice.xsd"
            pidx:transactionPurposeIndicator="Add"
            pidx:version="1.0">

            <!-- ======================================== -->
            <!-- Invoice Properties                        -->
            <!-- ======================================== -->

            <pidx:InvoiceProperties>

                <pidx:InvoiceNumber>
                    <xsl:value-of
                        select="concat('INV-', OrderNumber)"/>
                </pidx:InvoiceNumber>

                <pidx:InvoiceDate>
                    <xsl:value-of select="OrderDate"/>
                </pidx:InvoiceDate>

                <!-- Buyer / Customer -->

                <pidx:PartnerInformation
                    partnerRoleIndicator="SoldTo">

                    <pidx:PartnerIdentifier
                        partnerIdentifierIndicator="AssignedByBuyer">
                        <xsl:value-of select="Customer/CustomerID"/>
                    </pidx:PartnerIdentifier>

                    <pidx:PartnerName>
                        <xsl:value-of select="Customer/CompanyName"/>
                    </pidx:PartnerName>

                    <pidx:AddressInformation>
                        <pidx:AddressLine>
                            <xsl:value-of select="BillingAddress/Street"/>
                        </pidx:AddressLine>

                        <pidx:CityName>
                            <xsl:value-of select="BillingAddress/City"/>
                        </pidx:CityName>

                        <pidx:StateProvince>
                            <xsl:value-of select="BillingAddress/State"/>
                        </pidx:StateProvince>

                        <pidx:PostalCode>
                            <xsl:value-of select="BillingAddress/PostalCode"/>
                        </pidx:PostalCode>

                        <pidx:PostalCountry>
                            <xsl:value-of select="BillingAddress/Country"/>
                        </pidx:PostalCountry>
                    </pidx:AddressInformation>

                </pidx:PartnerInformation>

                <!-- Seller / Supplier -->

                <pidx:PartnerInformation
                    partnerRoleIndicator="Seller">

                    <pidx:PartnerIdentifier
                        partnerIdentifierIndicator="AssignedBySeller">
                        <xsl:value-of select="$SellerID"/>
                    </pidx:PartnerIdentifier>

                    <pidx:PartnerName>
                        <xsl:value-of select="$SellerName"/>
                    </pidx:PartnerName>

                    <pidx:AddressInformation>
                        <pidx:AddressLine>
                            <xsl:value-of select="$SellerStreet"/>
                        </pidx:AddressLine>

                        <pidx:CityName>
                            <xsl:value-of select="$SellerCity"/>
                        </pidx:CityName>

                        <pidx:StateProvince>
                            <xsl:value-of select="$SellerState"/>
                        </pidx:StateProvince>

                        <pidx:PostalCode>
                            <xsl:value-of select="$SellerPostalCode"/>
                        </pidx:PostalCode>

                        <pidx:PostalCountry>
                            <xsl:value-of select="$SellerCountry"/>
                        </pidx:PostalCountry>
                    </pidx:AddressInformation>

                </pidx:PartnerInformation>

                <pidx:InvoiceTypeCode>
                    ProductOrService
                </pidx:InvoiceTypeCode>

                <!-- Purchase order reference -->

                <pidx:PurchaseOrderInformation>

                    <pidx:PurchaseOrderNumber>
                        <xsl:value-of select="OrderNumber"/>
                    </pidx:PurchaseOrderNumber>

                    <pidx:PurchaseOrderIssuedDate>
                        <xsl:value-of select="OrderDate"/>
                    </pidx:PurchaseOrderIssuedDate>

                </pidx:PurchaseOrderInformation>

                <!-- Currency -->

                <pidx:PrimaryCurrency>
                    <pidx:CurrencyCode>
                        <xsl:value-of select="Currency"/>
                    </pidx:CurrencyCode>
                </pidx:PrimaryCurrency>

                <!-- Payment terms -->

                <pidx:PaymentTerms>
                    <pidx:PaymentTermsOfSale>
                        <xsl:value-of select="PaymentTerms"/>
                    </pidx:PaymentTermsOfSale>
                </pidx:PaymentTerms>

            </pidx:InvoiceProperties>

            <!-- ======================================== -->
            <!-- Invoice Details                           -->
            <!-- ======================================== -->

            <pidx:InvoiceDetails>

                <xsl:for-each select="$items">

                    <xsl:variable name="lineAmount"
                                  as="xs:decimal"
                                  select="f:line-total(.)"/>

                    <pidx:InvoiceLineItem>

                        <pidx:LineItemNumber>
                            <xsl:value-of select="position()"/>
                        </pidx:LineItemNumber>

                        <pidx:InvoiceQuantity>

                            <pidx:Quantity>
                                <xsl:value-of select="Quantity"/>
                            </pidx:Quantity>

                            <pidx:UnitOfMeasureCode>
                                EA
                            </pidx:UnitOfMeasureCode>

                        </pidx:InvoiceQuantity>

                        <pidx:LineItemInformation>

                            <pidx:LineItemIdentifier
                                identifierIndicator="AssignedBySeller">
                                <xsl:value-of select="ProductID"/>
                            </pidx:LineItemIdentifier>

                            <pidx:LineItemName>
                                <xsl:value-of select="Description"/>
                            </pidx:LineItemName>

                        </pidx:LineItemInformation>

                        <pidx:PurchaseOrderLineItemNumber>
                            <xsl:value-of select="position()"/>
                        </pidx:PurchaseOrderLineItemNumber>

                        <!-- Unit price -->

                        <pidx:Pricing>

                            <pidx:UnitPrice>

                                <pidx:MonetaryAmount>
                                    <xsl:value-of
                                        select="f:money(xs:decimal(UnitPrice))"/>
                                </pidx:MonetaryAmount>

                                <pidx:UnitOfMeasureCode>
                                    EA
                                </pidx:UnitOfMeasureCode>

                                <pidx:CurrencyCode>
                                    <xsl:value-of select="/PurchaseOrder/Currency"/>
                                </pidx:CurrencyCode>

                            </pidx:UnitPrice>

                        </pidx:Pricing>

                        <!-- Extended line amount -->

                        <pidx:LineItemTotal>

                            <pidx:MonetaryAmount>
                                <xsl:value-of select="f:money($lineAmount)"/>
                            </pidx:MonetaryAmount>

                            <pidx:CurrencyCode>
                                <xsl:value-of select="/PurchaseOrder/Currency"/>
                            </pidx:CurrencyCode>

                        </pidx:LineItemTotal>

                    </pidx:InvoiceLineItem>

                </xsl:for-each>

            </pidx:InvoiceDetails>

            <!-- ======================================== -->
            <!-- Invoice Summary                           -->
            <!-- ======================================== -->

            <pidx:InvoiceSummary>

                <pidx:TotalLineItems>
                    <xsl:value-of select="count($items)"/>
                </pidx:TotalLineItems>

                <pidx:InvoiceTotal>

                    <pidx:MonetaryAmount>
                        <xsl:value-of select="f:money($invoiceTotal)"/>
                    </pidx:MonetaryAmount>

                    <pidx:CurrencyCode>
                        <xsl:value-of select="Currency"/>
                    </pidx:CurrencyCode>

                </pidx:InvoiceTotal>

                <!-- Shipping -->

                <pidx:ShippingAmount>

                    <pidx:MonetaryAmount>
                        <xsl:value-of select="f:money($shipping)"/>
                    </pidx:MonetaryAmount>

                    <pidx:CurrencyCode>
                        <xsl:value-of select="Currency"/>
                    </pidx:CurrencyCode>

                </pidx:ShippingAmount>

                <!-- Merchandise subtotal -->

                <pidx:SubTotalAmount>

                    <pidx:MonetaryAmount>
                        <xsl:value-of select="f:money($subtotal)"/>
                    </pidx:MonetaryAmount>

                    <pidx:CurrencyCode>
                        <xsl:value-of select="Currency"/>
                    </pidx:CurrencyCode>

                </pidx:SubTotalAmount>

            </pidx:InvoiceSummary>

        </pidx:Invoice>

    </xsl:template>

</xsl:stylesheet>
