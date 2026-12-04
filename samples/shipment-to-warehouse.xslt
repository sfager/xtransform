<?xml version="1.0" encoding="UTF-8"?>
<xsl:stylesheet
    version="2.0"
    xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
    xmlns:xs="http://www.w3.org/2001/XMLSchema"
    xmlns:f="urn:example:shipment-functions"
    exclude-result-prefixes="xs f">

    <xsl:output
        method="xml"
        encoding="UTF-8"
        indent="yes"/>

    <!-- ================================================= -->
    <!-- Key: Lookup purchase orders by order number       -->
    <!-- ================================================= -->

    <xsl:key
        name="purchase-order-by-number"
        match="PurchaseOrder"
        use="OrderNumber"/>

    <!-- ================================================= -->
    <!-- Function: Normalize category names                -->
    <!-- ================================================= -->

    <xsl:function name="f:normalize-category" as="xs:string">
        <xsl:param name="value" as="xs:string"/>

        <xsl:sequence select="
            translate(
                normalize-space($value),
                'abcdefghijklmnopqrstuvwxyz ',
                'ABCDEFGHIJKLMNOPQRSTUVWXYZ_'
            )
        "/>
    </xsl:function>

    <!-- ================================================= -->
    <!-- Main transformation                               -->
    <!-- ================================================= -->

    <xsl:template match="/SupplierShipment">

        <WarehouseReceivingDocument>

            <DocumentNumber>
                <xsl:value-of select="ShipmentNumber"/>
            </DocumentNumber>

            <DocumentDate>
                <xsl:value-of select="ShipmentDate"/>
            </DocumentDate>

            <Supplier>
                <SupplierID>
                    <xsl:value-of select="Supplier/SupplierID"/>
                </SupplierID>

                <CompanyName>
                    <xsl:value-of select="Supplier/CompanyName"/>
                </CompanyName>
            </Supplier>

            <!-- ========================================= -->
            <!-- Group products by category                -->
            <!-- ========================================= -->

            <ProductCategories>

                <xsl:for-each-group
                    select="Items/Item"
                    group-by="f:normalize-category(Category)">

                    <xsl:sort select="current-grouping-key()"/>

                    <Category>

                        <CategoryCode>
                            <xsl:value-of select="current-grouping-key()"/>
                        </CategoryCode>

                        <ProductCount>
                            <xsl:value-of select="count(current-group())"/>
                        </ProductCount>

                        <TotalQuantity>
                            <xsl:value-of select="
                                sum(current-group()/Quantity)
                            "/>
                        </TotalQuantity>

                        <Products>

                            <xsl:for-each select="current-group()">

                                <Product>

                                    <LineNumber>
                                        <xsl:value-of select="LineNumber"/>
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

                                    <UnitOfMeasure>
                                        <xsl:value-of select="UnitOfMeasure"/>
                                    </UnitOfMeasure>

                                    <!-- ================= -->
                                    <!-- key() lookup       -->
                                    <!-- ================= -->

                                    <xsl:variable
                                        name="orderNumber"
                                        select="PurchaseOrderNumber"/>

                                    <PurchaseOrder>

                                        <xsl:variable
                                            name="order"
                                            select="
                                                key(
                                                    'purchase-order-by-number',
                                                    $orderNumber,
                                                    root(.)
                                                )
                                            "/>

                                        <OrderNumber>
                                            <xsl:value-of
                                                select="$order/OrderNumber"/>
                                        </OrderNumber>

                                        <Department>
                                            <xsl:value-of
                                                select="$order/Department"/>
                                        </Department>

                                    </PurchaseOrder>

                                    <!-- ================= -->
                                    <!-- tokenize() tags    -->
                                    <!-- ================= -->

                                    <Tags>

                                        <xsl:for-each
                                            select="tokenize(Tags, ';')">

                                            <Tag>
                                                <xsl:value-of
                                                    select="normalize-space(.)"/>
                                            </Tag>

                                        </xsl:for-each>

                                    </Tags>

                                    <!-- ================= -->
                                    <!-- tokenize() attrs   -->
                                    <!-- ================= -->

                                    <Attributes>

                                        <xsl:for-each
                                            select="tokenize(Attributes, '\|')">

                                            <xsl:variable
                                                name="attribute"
                                                select="tokenize(., '=')"/>

                                            <Attribute>

                                                <Name>
                                                    <xsl:value-of
                                                        select="$attribute[1]"/>
                                                </Name>

                                                <Value>
                                                    <xsl:value-of
                                                        select="$attribute[2]"/>
                                                </Value>

                                            </Attribute>

                                        </xsl:for-each>

                                    </Attributes>

                                </Product>

                            </xsl:for-each>

                        </Products>

                    </Category>

                </xsl:for-each-group>

            </ProductCategories>

            <!-- ========================================= -->
            <!-- Summary                                    -->
            <!-- ========================================= -->

            <ShipmentSummary>

                <TotalProducts>
                    <xsl:value-of select="count(Items/Item)"/>
                </TotalProducts>

                <TotalQuantity>
                    <xsl:value-of select="sum(Items/Item/Quantity)"/>
                </TotalQuantity>

                <TotalCategories>
                    <xsl:value-of select="
                        count(
                            distinct-values(
                                Items/Item/Category
                            )
                        )
                    "/>
                </TotalCategories>

            </ShipmentSummary>

        </WarehouseReceivingDocument>

    </xsl:template>

</xsl:stylesheet>
