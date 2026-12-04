<?xml version="1.0" encoding="UTF-8"?>
<xsl:stylesheet
    version="2.0"
    xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
    xmlns:xs="http://www.w3.org/2001/XMLSchema"
    xmlns:f="urn:example:invoice-functions"
    exclude-result-prefixes="xs f">

    <xsl:output
        method="xml"
        version="1.0"
        encoding="UTF-8"
        indent="yes"/>

    <!-- ================================================= -->
    <!-- Reusable calculation functions                     -->
    <!-- ================================================= -->

    <!-- Calculate an individual invoice line total -->
    <xsl:function name="f:line-total" as="xs:decimal">
        <xsl:param name="item" as="element(Item)"/>

        <xsl:sequence select="
            xs:decimal($item/Quantity)
            * xs:decimal($item/UnitPrice)
        "/>
    </xsl:function>

    <!-- Calculate merchandise subtotal -->
    <xsl:function name="f:subtotal" as="xs:decimal">
        <xsl:param name="items" as="element(Item)*"/>

        <xsl:sequence select="
            sum(
                for $item in $items
                return f:line-total($item)
            )
        "/>
    </xsl:function>

    <!-- Calculate tax -->
    <xsl:function name="f:calculate-tax" as="xs:decimal">
        <xsl:param name="subtotal" as="xs:decimal"/>
        <xsl:param name="tax-rate" as="xs:decimal"/>

        <xsl:sequence select="
            round-half-to-even($subtotal * $tax-rate, 2)
        "/>
    </xsl:function>

    <!-- Format decimal values as currency -->
    <xsl:function name="f:format-money" as="xs:string">
        <xsl:param name="amount" as="xs:decimal"/>

        <xsl:sequence select="
            format-number($amount, '0.00')
        "/>
    </xsl:function>

    <!-- ================================================= -->
    <!-- Main transformation                                -->
    <!-- ================================================= -->

    <xsl:template match="/PurchaseOrder">

        <!-- Collect purchase order items -->
        <xsl:variable name="items"
                      as="element(Item)*"
                      select="Items/Item"/>

        <!-- Calculate invoice amounts -->
        <xsl:variable name="subtotal"
                      as="xs:decimal"
                      select="f:subtotal($items)"/>

        <xsl:variable name="shipping"
                      as="xs:decimal"
                      select="xs:decimal(ShippingCost)"/>

        <xsl:variable name="tax-rate"
                      as="xs:decimal"
                      select="xs:decimal(TaxRate)"/>

        <xsl:variable name="tax"
                      as="xs:decimal"
                      select="f:calculate-tax($subtotal, $tax-rate)"/>

        <xsl:variable name="grand-total"
                      as="xs:decimal"
                      select="$subtotal + $shipping + $tax"/>

        <!-- Generate invoice -->
        <Invoice>

            <InvoiceNumber>
                <xsl:value-of select="
                    concat('INV-', OrderNumber)
                "/>
            </InvoiceNumber>

            <InvoiceDate>
                <xsl:value-of select="OrderDate"/>
            </InvoiceDate>

            <PurchaseOrderNumber>
                <xsl:value-of select="OrderNumber"/>
            </PurchaseOrderNumber>

            <Customer>
                <xsl:copy-of select="Customer/*"/>
            </Customer>

            <BillingAddress>
                <xsl:copy-of select="BillingAddress/*"/>
            </BillingAddress>

            <ShippingAddress>
                <xsl:copy-of select="ShippingAddress/*"/>
            </ShippingAddress>

            <PaymentTerms>
                <xsl:value-of select="PaymentTerms"/>
            </PaymentTerms>

            <Currency>
                <xsl:value-of select="Currency"/>
            </Currency>

            <!-- Generate invoice lines -->
            <InvoiceLines>

                <xsl:for-each select="$items">

                    <InvoiceLine>

                        <LineNumber>
                            <xsl:value-of select="position()"/>
                        </LineNumber>

                        <ProductID>
                            <xsl:value-of select="ProductID"/>
                        </ProductID>

                        <Description>
                            <xsl:value-of select="Description"/>
                        </Description>

                        <Quantity>
                            <xsl:value-of select="Quantity"/>
                        </Quantity>

                        <UnitPrice>
                            <xsl:value-of select="
                                f:format-money(xs:decimal(UnitPrice))
                            "/>
                        </UnitPrice>

                        <LineTotal>
                            <xsl:value-of select="
                                f:format-money(f:line-total(.))
                            "/>
                        </LineTotal>

                    </InvoiceLine>

                </xsl:for-each>

            </InvoiceLines>

            <!-- Invoice totals -->
            <Totals>

                <Subtotal>
                    <xsl:value-of select="
                        f:format-money($subtotal)
                    "/>
                </Subtotal>

                <ShippingCost>
                    <xsl:value-of select="
                        f:format-money($shipping)
                    "/>
                </ShippingCost>

                <TaxRate>
                    <xsl:value-of select="
                        format-number($tax-rate * 100, '0.00')
                    "/>
                </TaxRate>

                <TaxAmount>
                    <xsl:value-of select="
                        f:format-money($tax)
                    "/>
                </TaxAmount>

                <GrandTotal>
                    <xsl:value-of select="
                        f:format-money($grand-total)
                    "/>
                </GrandTotal>

            </Totals>

        </Invoice>

    </xsl:template>

</xsl:stylesheet>