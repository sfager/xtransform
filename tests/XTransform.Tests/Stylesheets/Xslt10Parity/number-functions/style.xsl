<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:value-of select="floor(-1.5)"/>|<xsl:value-of select="ceiling(-1.5)"/>|<xsl:value-of select="round(-1.5)"/>|<xsl:value-of select="round(2.5)"/>|<xsl:value-of select="round(0.5)"/>|<xsl:value-of select="sum(library/book/price)"/>|<xsl:value-of select="count(library/book)"/>|<xsl:value-of select="7 mod 3"/>|<xsl:value-of select="-7 mod 3"/>|<xsl:value-of select="7 mod -3"/>|<xsl:value-of select="5.5 mod 2"/>|<xsl:value-of select="10 div 4"/>|<xsl:value-of select="number(library/book[1]/price) + 1"/>|<xsl:value-of select="sum(library/missing)"/></xsl:template>
</xsl:stylesheet>
